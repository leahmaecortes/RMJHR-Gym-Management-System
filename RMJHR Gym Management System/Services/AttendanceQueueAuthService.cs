using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

// Handles authentication for attendance queue and admin access
public static class AttendanceQueueAuth
{
    // Authentication scheme name for attendance queue login
    public const string Scheme = "AttendanceQueue";
    // Claim name used to identify queue mode users
    public const string QueueModeClaim = "AttendanceQueueMode";
    // Value that confirms queue mode access
    public const string QueueModeValue = "true";
    // Roles allowed to access attendance queue
    public static readonly string[] AllowedRoles = ["Admin"];

    // Checks if the current user is logged in with queue mode access
    public static bool IsQueueUser(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && user.HasClaim(QueueModeClaim, QueueModeValue);
}

// Stores the authentication scheme for admin login
public static class AdminAuth
{
    public const string Scheme = "Admin";
}

// Stores the result of a login attempt
public sealed record AttendanceQueueLoginResult(bool Success, string Message, User? User = null);

// Defines methods needed for attendance queue authentication
public interface IAttendanceQueueAuthService
{
    AttendanceQueueLoginResult ValidateCredentials(string? username, string? password);
}

// Defines methods needed for admin account authentication
public interface IAdminAuthService
{
    AttendanceQueueLoginResult ValidateAccountCredentials(string? usernameOrEmail, string? password);
}

// Handles user login validation and password security
public sealed class AttendanceQueueAuthService : IAttendanceQueueAuthService, IAdminAuthService
{
    // Password hashing settings
    private const int PasswordIterations = 100_000;
    private const int PasswordSaltSize = 16;
    private const int PasswordKeySize = 32;
    // Database connection
    private readonly ApplicationDbContext _db;

    // Initializes the authentication service
    public AttendanceQueueAuthService(ApplicationDbContext db) => _db = db;

    // Validates login for attendance queue users
    public AttendanceQueueLoginResult ValidateCredentials(string? username, string? password)
    {
        var normalizedUsername = username?.Trim() ?? string.Empty;
        var submittedPassword = password ?? string.Empty;
        // Checks if username and password were provided
        if (string.IsNullOrWhiteSpace(normalizedUsername) || string.IsNullOrWhiteSpace(submittedPassword))
            return new(false, "Username and password are required.");

        // Searches for an active user account
        var normalizedLogin = normalizedUsername.ToUpper();
        var user = _db.Users.AsNoTracking()
            .FirstOrDefault(item =>
                (item.Username.ToUpper() == normalizedLogin || item.Email.ToUpper() == normalizedLogin) &&
                item.IsActive);
        // Checks if password is correct
        if (user is null || !VerifyPassword(submittedPassword, user.Password))
            return new(false, "Invalid username or password.");
        // Checks if the user has permission to access attendance queue
        if (!AttendanceQueueAuth.AllowedRoles.Contains(user.Role, StringComparer.OrdinalIgnoreCase))
            return new(false, "This account is not allowed to use the Attendance Queue.");

        return new(true, string.Empty, user);
    }
    // Validates normal admin account login
    public AttendanceQueueLoginResult ValidateAccountCredentials(string? usernameOrEmail, string? password)
    {
        var normalizedUsername = usernameOrEmail?.Trim() ?? string.Empty;
        var submittedPassword = password ?? string.Empty;
        // Checks required login fields
        if (string.IsNullOrWhiteSpace(normalizedUsername) || string.IsNullOrWhiteSpace(submittedPassword))
            return new(false, "Username and password are required.");
        // Finds the active user account
        var normalizedLogin = normalizedUsername.ToUpper();
        var user = _db.Users.AsNoTracking()
            .FirstOrDefault(item =>
                (item.Username.ToUpper() == normalizedLogin || item.Email.ToUpper() == normalizedLogin) &&
                item.IsActive);
        // Verifies the password
        if (user is null || !VerifyPassword(submittedPassword, user.Password))
            return new(false, "Invalid username or password.");

        return new(true, string.Empty, user);
    }

    // Converts plain password into a secure hashed password
    public static string HashPassword(string password)
    {
        // Creates random salt for password security
        var salt = RandomNumberGenerator.GetBytes(PasswordSaltSize);
        // Generates secure password hash using PBKDF2
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, PasswordIterations, HashAlgorithmName.SHA256, PasswordKeySize);
        return $"PBKDF2-SHA256${PasswordIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    // Checks if entered password matches stored password hash
    public static bool VerifyPassword(string submittedPassword, string storedPassword)
    {
        // Supports old plain text passwords for compatibility
        if (!storedPassword.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal))
            return string.Equals(storedPassword, submittedPassword, StringComparison.Ordinal);

        // Separates stored hash information
        var parts = storedPassword.Split('$');
        if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations)) return false;

        try
        {
            // Gets stored salt and hash values
            var salt = Convert.FromBase64String(parts[2]);
            var expectedKey = Convert.FromBase64String(parts[3]);
            // Creates hash from entered password
            var submittedKey = Rfc2898DeriveBytes.Pbkdf2(submittedPassword, salt, iterations, HashAlgorithmName.SHA256, expectedKey.Length);
            // Securely compares both hashes
            return CryptographicOperations.FixedTimeEquals(submittedKey, expectedKey);
        }
        catch (FormatException)
        {
            // Returns false if stored hash format is invalid
            return false;
        }
    }
}
