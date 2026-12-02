using Identity.Api.Data;
using Identity.Api.Domain.Entities;
using Identity.Api.DTOs;
using Identity.Api.Exceptions;
using Identity.Api.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api.Services;

public interface IAuthService
{
    Task<UserProfileResponse> RegisterAsync(RegisterRequest request, string role = AppRoles.User, CancellationToken ct = default);
    Task<AuthTokenResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<UserProfileResponse> GetProfileAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<UserProfileResponse>> GetAllUsersAsync(CancellationToken ct = default);
    Task<UserProfileResponse> UpdateUserRoleAsync(Guid userId, string newRole, CancellationToken ct = default);
}

public class AuthService : IAuthService
{
    private readonly IdentityDbContext _db;
    private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IdentityDbContext db,
        IPasswordHasher<ApplicationUser> passwordHasher,
        IJwtTokenService jwtTokenService,
        ILogger<AuthService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _logger = logger;
    }

    public async Task<UserProfileResponse> RegisterAsync(
        RegisterRequest request,
        string role = AppRoles.User,
        CancellationToken ct = default)
    {
        ValidatePasswordStrength(request.Password);

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var exists = await _db.Users.AsNoTracking().AnyAsync(u => u.Email == normalizedEmail, ct);
        if (exists)
            throw new ConflictException("An account with this email already exists.");

        var user = new ApplicationUser
        {
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Role = role,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        // Never store plaintext passwords — hash with ASP.NET Core PBKDF2 PasswordHasher
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        await _db.Users.AddAsync(user, ct);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Registered user {UserId} with role {Role}", user.Id, user.Role);
        return MapProfile(user);
    }

    public async Task<AuthTokenResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

        if (user is null || !user.IsActive)
        {
            _logger.LogWarning("Failed login attempt for non-existent or inactive account.");
            throw new UnauthorizedCredentialsException();
        }

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            _logger.LogWarning("Failed login attempt for user {UserId}.", user.Id);
            throw new UnauthorizedCredentialsException();
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
            await _db.SaveChangesAsync(ct);
        }

        var (token, expiresAtUtc) = _jwtTokenService.GenerateToken(user);
        _logger.LogInformation("User {UserId} authenticated successfully.", user.Id);

        return new AuthTokenResponse(token, "Bearer", expiresAtUtc, MapProfile(user));
    }

    public async Task<UserProfileResponse> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User not found.");
        return MapProfile(user);
    }

    public async Task<IReadOnlyList<UserProfileResponse>> GetAllUsersAsync(CancellationToken ct = default)
    {
        var users = await _db.Users.AsNoTracking().OrderBy(u => u.CreatedAtUtc).ToListAsync(ct);
        return users.Select(MapProfile).ToList();
    }

    public async Task<UserProfileResponse> UpdateUserRoleAsync(Guid userId, string newRole, CancellationToken ct = default)
    {
        if (newRole is not (AppRoles.Admin or AppRoles.User))
            throw new SecurityApiException($"Invalid role '{newRole}'. Allowed roles: Admin, User.");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User not found.");

        user.Role = newRole;
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Updated role for user {UserId} to {Role}", user.Id, newRole);
        return MapProfile(user);
    }

    private static void ValidatePasswordStrength(string password)
    {
        var hasUpper = password.Any(char.IsUpper);
        var hasLower = password.Any(char.IsLower);
        var hasDigit = password.Any(char.IsDigit);

        if (!hasUpper || !hasLower || !hasDigit)
            throw new SecurityApiException("Password must contain at least one uppercase letter, one lowercase letter, and one digit.");
    }

    private static UserProfileResponse MapProfile(ApplicationUser u) =>
        new(u.Id, u.FullName, u.Email, u.Role, u.CreatedAtUtc);
}
