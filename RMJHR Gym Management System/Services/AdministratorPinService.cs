using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

// Handles administrator PIN creation, verification, and security rules
public sealed class AdministratorPinService : IAdministratorPinService
{
    // Security settings used for PIN hashing
    private const int PinIterations = 100_000;
    private const int PinSaltSize = 16;
    private const int PinKeySize = 32;
    // Defines how long the PIN will be locked after too many failed attempts
    private static readonly TimeSpan PinLockoutDuration = TimeSpan.FromMinutes(15);
    // Database connection
    private readonly ApplicationDbContext _db;
    // Provides the current application date and time
    private readonly IAppDateTimeProvider _clock;

    // Initializes the service with database and time provider
    public AdministratorPinService(ApplicationDbContext db, IAppDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    // Checks if the entered PIN is valid
    public AdministratorPinResult VerifyAdministratorPin(string pin)
    {
        // Rejects empty PIN input
        if (string.IsNullOrWhiteSpace(pin))
            return Failure();

        var submittedPin = pin.Trim();
        var now = _clock.Now;
        // Gets active administrator PIN records
        var activePins = _db.AdministratorSecurityPins
            .Include(item => item.AdministratorUser)
            .Where(item => item.IsActive &&
                item.AdministratorUser != null &&
                item.AdministratorUser.IsActive &&
                item.AdministratorUser.Role == "Admin" &&
                (item.LockedUntil == null || item.LockedUntil <= now))
            .ToList();

        // Checks the entered PIN against stored PIN hashes
        foreach (var securityPin in activePins)
        {
            if (!VerifyPin(submittedPin, securityPin.PinHash)) continue;

            // Resets failed attempts after successful verification
            securityPin.FailedAttemptCount = 0;
            securityPin.LockedUntil = null;
            securityPin.UpdatedAt = now;
            return new AdministratorPinResult(true, string.Empty, securityPin.AdministratorUser!.Username);
        }

        // Adds failed attempts when the PIN is incorrect
        foreach (var securityPin in activePins)
        {
            securityPin.FailedAttemptCount += 1;
            securityPin.UpdatedAt = now;
            // Locks the PIN after 5 failed attempts
            if (securityPin.FailedAttemptCount >= 5)
                securityPin.LockedUntil = now.Add(PinLockoutDuration);
        }

        return Failure();
    }

    // Creates or updates the administrator PIN
    public AdministratorPinResult SetAdministratorPin(string administratorUserName, string pin)
    {
        var userName = administratorUserName?.Trim() ?? string.Empty;

        // Checks if the administrator username exists
        if (string.IsNullOrWhiteSpace(userName))
            return new AdministratorPinResult(false, "You must be signed in as an administrator.");
        // Validates PIN length
        if (string.IsNullOrWhiteSpace(pin) || pin.Trim().Length < 4 || pin.Trim().Length > 32)
            return new AdministratorPinResult(false, "PIN must be 4 to 32 characters.");
        // Allows digits only for administrator PIN
        if (!pin.Trim().All(char.IsDigit))
            return new AdministratorPinResult(false, "PIN must contain digits only.");

        // Finds the active administrator account
        var administrator = _db.Users
            .SingleOrDefault(user => user.Username == userName && user.Role == "Admin" && user.IsActive);
        if (administrator is null)
            return new AdministratorPinResult(false, "Only an active administrator account can set an administrator PIN.");

        var now = _clock.Now;
        // Disables previous active PIN records
        var existingPins = _db.AdministratorSecurityPins
            .Where(item => item.AdministratorUserId == administrator.Id && item.IsActive)
            .ToList();

        foreach (var existingPin in existingPins)
        {
            existingPin.IsActive = false;
            existingPin.UpdatedAt = now;
        }

        // Saves the new hashed administrator PIN
        _db.AdministratorSecurityPins.Add(new AdministratorSecurityPin
        {
            AdministratorUserId = administrator.Id,
            PinHash = HashPin(pin.Trim()),
            CreatedAt = now,
            UpdatedAt = now,
            FailedAttemptCount = 0,
            LockedUntil = null,
            IsActive = true
        });

        _db.SaveChanges();
        return new AdministratorPinResult(true, "Administrator PIN updated successfully.", administrator.Username);
    }

    // Returns a failed PIN result 
    private static AdministratorPinResult Failure() =>
        new(false, "Administrator authorisation failed. Check the PIN and try again.");

    // Converts the PIN into a secure hashed format
    private static string HashPin(string pin)
    {
        // Creates a random salt for additional security
        var salt = RandomNumberGenerator.GetBytes(PinSaltSize);
        // Generates a secure hash using PBKDF2.
        var key = Rfc2898DeriveBytes.Pbkdf2(pin, salt, PinIterations, HashAlgorithmName.SHA256, PinKeySize);
        return $"PBKDF2-SHA256${PinIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    // Compares entered PIN with the stored hash
    private static bool VerifyPin(string pin, string storedHash)
    {
        try
        {
            // Separates hash information into parts
            var parts = storedHash.Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256" || !int.TryParse(parts[1], out var iterations))
                return false;

            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            // Creates a hash from the entered PIN for comparison
            var actual = Rfc2898DeriveBytes.Pbkdf2(pin, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            // Securely compares both hashes
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {

            // Returns false if stored hash format is invalid.
            return false;
        }
    }
}
