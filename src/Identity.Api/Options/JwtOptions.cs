namespace Identity.Api.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "Identity.Api";
    public string Audience { get; set; } = "Identity.Api.Clients";
    public string SigningKey { get; set; } = "local_dev_jwt_signing_key_must_be_at_least_32_bytes";
    public int ExpirationMinutes { get; set; } = 60;
}

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";
    public int AuthPermitLimit { get; set; } = 10;
    public int WindowSeconds { get; set; } = 60;
}
