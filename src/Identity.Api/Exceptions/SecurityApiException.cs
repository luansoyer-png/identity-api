namespace Identity.Api.Exceptions;

public class SecurityApiException : Exception
{
    public int StatusCode { get; }

    public SecurityApiException(string message, int statusCode = StatusCodes.Status400BadRequest)
        : base(message)
    {
        StatusCode = statusCode;
    }
}

public class UnauthorizedCredentialsException : SecurityApiException
{
    public UnauthorizedCredentialsException()
        : base("Invalid email or password.", StatusCodes.Status401Unauthorized)
    {
    }
}

public class ConflictException : SecurityApiException
{
    public ConflictException(string message) : base(message, StatusCodes.Status409Conflict) { }
}

public class NotFoundException : SecurityApiException
{
    public NotFoundException(string message) : base(message, StatusCodes.Status404NotFound) { }
}
