using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AutoMapper;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using myWebApi1.DTOs;
using myWebApi1.Exceptions;
using myWebApi1.Models;
using myWebApi1.Repositories;
using myWebApi1.Settings;

namespace myWebApi1.Services;

// ---------- Хешування паролів (PBKDF2-SHA256, сіль 16 байт, 100 000 ітерацій) ----------
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string storedHash);
}

public class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16, KeySize = 32, Iterations = 100_000;
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algorithm, KeySize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public bool Verify(string password, string storedHash)
    {
        var parts = storedHash.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations)) return false;
        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}

// ---------- Генерація JWT ----------
public interface ITokenService
{
    (string token, DateTime expiresAt) CreateAccessToken(User user);
    (string token, DateTime expiresAt) CreateRefreshToken();
    string HashRefreshToken(string refreshToken);

    /// <summary>Читає claims з access token без перевірки строку дії (для refresh).</summary>
    ClaimsPrincipal? GetPrincipalFromExpiredToken(string accessToken);
}

public class TokenService : ITokenService
{
    private readonly JwtSettings _jwt;
    private readonly TimeProvider _clock;

    public TokenService(IOptions<JwtSettings> jwt, TimeProvider clock)
    {
        _jwt = jwt.Value;
        _clock = clock;
    }

    private SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(_jwt.SecretKey));

    public (string token, DateTime expiresAt) CreateAccessToken(User user)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_jwt.AccessTokenMinutes);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id!),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public (string token, DateTime expiresAt) CreateRefreshToken() =>
        (Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
         _clock.GetUtcNow().UtcDateTime.AddDays(_jwt.RefreshTokenDays));

    public string HashRefreshToken(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

    public ClaimsPrincipal? GetPrincipalFromExpiredToken(string accessToken)
    {
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = _jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = SigningKey,
            ValidateLifetime = false // токен може бути вже простроченим
        };
        try
        {
            var principal = new JwtSecurityTokenHandler().ValidateToken(accessToken, parameters, out var validated);
            return validated is JwtSecurityToken jwt &&
                   jwt.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.OrdinalIgnoreCase)
                ? principal
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}

// ---------- Реєстрація / вхід / оновлення токенів ----------
public interface IAuthService
{
    Task<UserResponseDto> RegisterAsync(RegisterUserDto dto);
    Task<TokenResponseDto> LoginAsync(LoginDto dto);
    Task<TokenResponseDto> RefreshAsync(RefreshTokenRequestDto dto);
}

public class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly IMapper _mapper;
    private readonly TimeProvider _clock;

    public AuthService(IUserRepository users, IPasswordHasher hasher, ITokenService tokens, IMapper mapper, TimeProvider clock)
    {
        _users = users;
        _hasher = hasher;
        _tokens = tokens;
        _mapper = mapper;
        _clock = clock;
    }

    public async Task<UserResponseDto> RegisterAsync(RegisterUserDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _users.GetByEmailAsync(email) != null)
            throw new BusinessRuleException($"Користувач з email {email} вже існує.");

        var user = new User
        {
            Email = email,
            PasswordHash = _hasher.Hash(dto.Password),
            Role = Roles.User // роль Admin не можна отримати через публічну реєстрацію
        };
        await _users.CreateAsync(user);
        return _mapper.Map<UserResponseDto>(user);
    }

    public async Task<TokenResponseDto> LoginAsync(LoginDto dto)
    {
        var user = await _users.GetByEmailAsync(dto.Email);
        if (user == null || !_hasher.Verify(dto.Password, user.PasswordHash))
            throw new AuthException("Невірний email або пароль.");

        return await IssueTokensAsync(user);
    }

    public async Task<TokenResponseDto> RefreshAsync(RefreshTokenRequestDto dto)
    {
        var principal = _tokens.GetPrincipalFromExpiredToken(dto.AccessToken)
                        ?? throw new AuthException("Некоректний access token.");
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? throw new AuthException("Access token не містить ідентифікатора користувача.");

        var user = await _users.GetByIdAsync(userId) ?? throw new AuthException("Користувача не знайдено.");

        // Відповідність токена користувачу, строк дії, можливість використання (одноразовий)
        if (user.RefreshTokenHash == null || user.RefreshTokenHash != _tokens.HashRefreshToken(dto.RefreshToken))
            throw new AuthException("Refresh token недійсний або вже використаний.");
        if (user.RefreshTokenExpiresAt is null || user.RefreshTokenExpiresAt <= _clock.GetUtcNow().UtcDateTime)
            throw new AuthException("Строк дії refresh token минув. Увійдіть повторно.");

        return await IssueTokensAsync(user); // ротація: старий refresh token замінюється новим
    }

    private async Task<TokenResponseDto> IssueTokensAsync(User user)
    {
        var (access, accessExp) = _tokens.CreateAccessToken(user);
        var (refresh, refreshExp) = _tokens.CreateRefreshToken();

        user.RefreshTokenHash = _tokens.HashRefreshToken(refresh);
        user.RefreshTokenExpiresAt = refreshExp;
        await _users.UpdateAsync(user.Id!, user);

        return new TokenResponseDto
        {
            AccessToken = access,
            AccessTokenExpiresAt = accessExp,
            RefreshToken = refresh,
            RefreshTokenExpiresAt = refreshExp
        };
    }
}
