namespace myWebApi1.Exceptions;

/// <summary>
/// Базовий бізнес-виняток. Сервіси кидають його нащадків, а ExceptionHandlingMiddleware
/// перетворює їх на HTTP-відповідь (ProblemDetails) з відповідним кодом.
/// </summary>
public abstract class AppException : Exception
{
    protected AppException(string message, int statusCode, string title) : base(message)
    {
        StatusCode = statusCode;
        Title = title;
    }

    public int StatusCode { get; }
    public string Title { get; }
}

/// <summary>400 — вхідні дані некоректні.</summary>
public class BadRequestException : AppException
{
    public BadRequestException(string message) : base(message, StatusCodes.Status400BadRequest, "Некоректні вхідні дані") { }
}

/// <summary>404 — потрібної сутності не існує.</summary>
public class NotFoundException : AppException
{
    public NotFoundException(string entity, string id)
        : base($"{entity} з Id '{id}' не знайдено.", StatusCodes.Status404NotFound, "Сутність не знайдено") { }
}

/// <summary>409 — операція суперечить поточному стану сутності або бізнес-правилу.</summary>
public class BusinessRuleException : AppException
{
    public BusinessRuleException(string message) : base(message, StatusCodes.Status409Conflict, "Порушено бізнес-правило") { }
}

/// <summary>401 — неправильні облікові дані або недійсний refresh token.</summary>
public class AuthException : AppException
{
    public AuthException(string message) : base(message, StatusCodes.Status401Unauthorized, "Помилка автентифікації") { }
}
