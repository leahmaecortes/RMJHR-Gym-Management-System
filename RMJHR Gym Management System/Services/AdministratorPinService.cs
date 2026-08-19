using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed class AdministratorPinService : IAdministratorPinService
{
    private const int PinIterations = 100_000;
    private const int PinSaltSize = 16;
    private const int PinKeySize = 32;
    private static readonly TimeSpan PinLockoutDuration = TimeSpan.FromMinutes(15);
    private readonly ApplicationDbContext _db;
    private readonly IAppDateTimeProvider _clock;

    public AdministratorPinService(ApplicationDbContext db, IAppDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public AdministratorPinResult VerifyAdministratorPin(string pin)
    {
        if (string.IsNullOrWhiteSpace(pin))
            return Failure();

        var submittedPin = pin.Trim();
        var now = _clock.Now;
        var activePins = _db.AdministratorSecurityPins
            .Include(item => item.AdministratorUser)
            .Where(item => item.IsActive &&
                item.AdministratorUser != null &&
                item.AdministratorUser.IsActive &&
                item.AdministratorUser.Role == "Admin" &&
                (item.LockedUntil == null || item.LockedUntil <= now))
            .ToList();

        foreach (var securityPin in activePins)
        {
            if (!VerifyPin(submittedPin, securityPin.PinHash)) continue;

            securityPin.FailedAttemptCount = 0;
            securityPin.LockedUntil = null;
            securityPin.UpdatedAt = now;
            return new AdministratorPinResult(true, string.Empty, securityPin.AdministratorUser!.Username);
        }

        foreach (var securityPin in activePins)
        {
            securityPin.FailedAttemptCount += 1;
            securityPin.UpdatedAt = now;
            if (securityPin.FailedAttemptCount >= 5)
                securityPin.LockedUntil = now.Add(PinLockoutDuration);
        }

        return Failure();
    }

    public AdministratorPinResult SetAdministratorPin(string administratorUserName, string pin)
    {
        var userName = administratorUserName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(userName))
            return new AdministratorPinResult(false, "You must be signed in as an administrator.");
        if (string.IsNullOrWhiteSpace(pin) || pin.Trim().Length < 4 || pin.Trim().Length > 32)
            return new AdministratorPinResult(false, "PIN must be 4 to 32 characters.");
        if (!pin.Trim().All(char.IsDigit))
            return new AdministratorPinResult(false, "PIN must contain digits only.");

        var administrator = _db.Users
            .SingleOrDefault(user => user.Username == userName && user.Role == "Admin" && user.IsActive);
        if (administrator is null)
            return new AdministratorPinResult(false, "Only an active administrator account can set an administrator PIN.");

        var now = _clock.Now;
        var existingPins = _db.AdministratorSecurityPins
            .Where(item => item.AdministratorUserId == administrator.Id && item.IsActive)
            .ToList();

        foreach (var existingPin in existingPins)
        {
            existingPin.IsActive = false;
            existingPin.UpdatedAt = now;
        }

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

    private static AdministratorPinResult Failure() =>
        new(false, "Administrator authorisation failed. Check the PIN and try again.");

    private static string HashPin(string pin)
    {
        var salt = RandomNumberGenerator.GetBytes(PinSaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(pin, salt, PinIterations, HashAlgorithmName.SHA256, PinKeySize);
        return $"PBKDF2-SHA256${PinIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    private static bool VerifyPin(string pin, string storedHash)
    {
        try
        {
            var parts = storedHash.Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256" || !int.TryParse(parts[1], out var iterations))
                return false;

            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(pin, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
