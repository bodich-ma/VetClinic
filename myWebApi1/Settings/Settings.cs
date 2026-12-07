namespace myWebApi1.Settings;

/// <summary>Параметри підключення до MongoDB (секція "MongoDbSettings" в appsettings.json).</summary>
public class MongoDbSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
}

/// <summary>Параметри JWT (секція "JwtSettings").</summary>
public class JwtSettings
{
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

/// <summary>Обліковий запис адміністратора, що створюється під час першого запуску.</summary>
public class AdminSeedSettings
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
