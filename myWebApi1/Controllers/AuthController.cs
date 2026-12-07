using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using myWebApi1.DTOs;
using myWebApi1.Services;

namespace myWebApi1.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    public AuthController(IAuthService auth) => _auth = auth;

    /// <summary>Реєстрація користувача (роль User), пароль зберігається як хеш PBKDF2.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<UserResponseDto>> Register(RegisterUserDto dto) =>
        StatusCode(StatusCodes.Status201Created, await _auth.RegisterAsync(dto));

    /// <summary>Вхід: перевірка облікових даних і видача пари access/refresh token.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<TokenResponseDto>> Login(LoginDto dto) => Ok(await _auth.LoginAsync(dto));

    /// <summary>Оновлення пари токенів за дійсним refresh token (ротація).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<TokenResponseDto>> Refresh(RefreshTokenRequestDto dto) => Ok(await _auth.RefreshAsync(dto));

    /// <summary>Дані поточного користувача з JWT (перевірка claims).</summary>
    [HttpGet("me")]
    [Authorize]
    public ActionResult<UserResponseDto> Me() => Ok(new UserResponseDto
    {
        Id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
        Email = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty,
        Role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty
    });
}
