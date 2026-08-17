using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public static class AttendanceQueueAuth
{
    public const string Scheme = "AttendanceQueue";
    public const string QueueModeClaim = "AttendanceQueueMode";
    public const string QueueModeValue = "true";

    public static readonly string[] AllowedRoles = ["Admin"];

    public static bool IsQueueUser(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && user.HasClaim(QueueModeClaim, QueueModeValue);
}

public static class AdminAuth
{
    public const string Scheme = "Admin";
}

public sealed record AttendanceQueueLoginResult(bool Success, string Message, User? User = null);

public interface IAttendanceQueueAuthService
{
    AttendanceQueueLoginResult ValidateCredentials(string? username, string? password);
}

public interface IAdminAuthService
{
    AttendanceQueueLoginResult ValidateAccountCredentials(string? usernameOrEmail, string? password);
}

public sealed class AttendanceQueueAuthService : IAttendanceQueueAuthService, IAdminAuthService
{
    private const int PasswordIterations = 100_000;
    private const int PasswordSaltSize = 16;
    private const int PasswordKeySize = 32;
    private readonly ApplicationDbContext _db;

    public AttendanceQueueAuthService(ApplicationDbContext db) => _db = db;

    public AttendanceQueueLoginResult ValidateCredentials(string? username, string? password)
    {
        var normalizedUsername = username?.Trim() ?? string.Empty;
        var submittedPassword = password ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedUsername) || string.IsNullOrWhiteSpace(submittedPassword))
            return new(false, "Username and password are required.");

        var normalizedLogin = normalizedUsername.ToUpper();
        var user = _db.Users.AsNoTracking()
            .FirstOrDefault(item =>
                (item.Username.ToUpper() == normalizedLogin || item.Email.ToUpper() == normalizedLogin) &&
                item.IsActive);
        if (user is null || !VerifyPassword(submittedPassword, user.Password))
            return new(false, "Invalid username or password.");

        if (!AttendanceQueueAuth.AllowedRoles.Contains(user.Role, StringComparer.OrdinalIgnoreCase))
            return new(false, "This account is not allowed to use the Attendance Queue.");

        return new(true, string.Empty, user);
    }

    public AttendanceQueueLoginResult ValidateAccountCredentials(string? usernameOrEmail, string? password)
    {
        var normalizedUsername = usernameOrEmail?.Trim() ?? string.Empty;
        var submittedPassword = password ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedUsername) || string.IsNullOrWhiteSpace(submittedPassword))
            return new(false, "Username and password are required.");

        var normalizedLogin = normalizedUsername.ToUpper();
        var user = _db.Users.AsNoTracking()
            .FirstOrDefault(item =>
                (item.Username.ToUpper() == normalizedLogin || item.Email.ToUpper() == normalizedLogin) &&
                item.IsActive);
        if (user is null || !VerifyPassword(submittedPassword, user.Password))
            return new(false, "Invalid username or password.");

        return new(true, string.Empty, user);
    }

    public static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(PasswordSaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, PasswordIterations, HashAlgorithmName.SHA256, PasswordKeySize);
        return $"PBKDF2-SHA256${PasswordIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public static bool VerifyPassword(string submittedPassword, string storedPassword)
    {
        if (!storedPassword.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal))
            return string.Equals(storedPassword, submittedPassword, StringComparison.Ordinal);

        var parts = storedPassword.Split('$');
        if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations)) return false;

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expectedKey = Convert.FromBase64String(parts[3]);
            var submittedKey = Rfc2898DeriveBytes.Pbkdf2(submittedPassword, salt, iterations, HashAlgorithmName.SHA256, expectedKey.Length);
            return CryptographicOperations.FixedTimeEquals(submittedKey, expectedKey);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
