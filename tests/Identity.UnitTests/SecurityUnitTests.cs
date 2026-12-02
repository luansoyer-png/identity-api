using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Identity.Api.Domain.Entities;
using Identity.Api.Options;
using Identity.Api.Security;
using Microsoft.AspNetCore.Identity;

namespace Identity.UnitTests;

public class SecurityUnitTests
{
    [Fact]
    public void JwtTokenService_GeneratesValidTokenWithExpectedClaims()
    {
        var opts = Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            Issuer = "Identity.Api",
            Audience = "Identity.Api.Clients",
            SigningKey = "unit_test_jwt_signing_key_with_sufficient_length_12345",
            ExpirationMinutes = 30
        });

        var service = new JwtTokenService(opts);
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FullName = "Admin User",
            Email = "admin@example.com",
            Role = AppRoles.Admin
        };

        var (token, expiresAtUtc) = service.GenerateToken(user);

        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.True(expiresAtUtc > DateTime.UtcNow.AddMinutes(25));

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal("Identity.Api", parsed.Issuer);
        Assert.Contains(parsed.Claims, c => c.Type == ClaimTypes.Role && c.Value == AppRoles.Admin);
        Assert.Contains(parsed.Claims, c => c.Type == JwtRegisteredClaimNames.Email && c.Value == "admin@example.com");
    }

    [Fact]
    public void PasswordHasher_NeverStoresPlaintext_AndVerifiesCorrectly()
    {
        var hasher = new PasswordHasher<ApplicationUser>();
        var user = new ApplicationUser { Email = "dev@example.com" };
        const string plain = "StrongPass123";

        var hash = hasher.HashPassword(user, plain);

        Assert.NotEqual(plain, hash);
        Assert.DoesNotContain(plain, hash);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, hash, plain));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, hash, "WrongPass123"));
    }
}
