using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Identity.Api.Data;
using Identity.Api.Domain.Entities;
using Identity.Api.DTOs;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.IntegrationTests;

public class AuthAndRbacEndpointTests : IClassFixture<IdentityWebApplicationFactory>
{
    private readonly IdentityWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AuthAndRbacEndpointTests(IdentityWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Register_Login_Validate_And_RbacAuthorization_WorkEndToEnd()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        const string password = "UserPass123!";

        // 1. Register regular user
        var regResp = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            FullName = "Regular User",
            Email = email,
            Password = password
        });
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var created = (await regResp.Content.ReadFromJsonAsync<UserProfileResponse>())!;
        Assert.Equal(AppRoles.User, created.Role);

        // Verify password is stored hashed, never in plaintext
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var entity = db.Users.Single(u => u.Email == email);
            Assert.NotEqual(password, entity.PasswordHash);
            Assert.DoesNotContain(password, entity.PasswordHash);
        }

        // 2. Unauthenticated request to protected route -> 401
        var unauthResp = await _client.GetAsync("/api/users/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

        // 3. Login as regular user -> JWT token
        var loginResp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var auth = (await loginResp.Content.ReadFromJsonAsync<AuthTokenResponse>())!;
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));

        // 4. Access /api/users/me and /api/auth/validate with JWT -> 200
        using var userClient = _factory.CreateClient();
        userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var meResp = await userClient.GetAsync("/api/users/me");
        Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);

        var validateResp = await userClient.GetAsync("/api/auth/validate");
        Assert.Equal(HttpStatusCode.OK, validateResp.StatusCode);

        // 5. Regular user accessing Admin route -> 403 Forbidden
        var forbiddenResp = await userClient.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        // 6. Login as Admin and access /api/admin/users -> 200 OK
        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "admin@identity.local",
            Password = "AdminPass123!"
        });
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var adminAuth = (await adminLogin.Content.ReadFromJsonAsync<AuthTokenResponse>())!;

        using var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        var adminUsersResp = await adminClient.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.OK, adminUsersResp.StatusCode);
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_ForWrongPassword()
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "admin@identity.local",
            Password = "WrongPassword123!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Register_ReturnsBadRequest_ForWeakPassword()
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            FullName = "Weak User",
            Email = $"weak-{Guid.NewGuid():N}@example.com",
            Password = "alllowercase"
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
