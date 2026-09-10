using Microsoft.Extensions.Options;

namespace RMJHR_Gym_Management_System.Services;

// Stores date and time settings from application configuration
public sealed class AppDateTimeOptions
{
    // Stores the selected time zone name
    public string? TimeZoneId { get; set; }
    // Determines if the configured time zone should be used
    public bool UseConfiguredTimeZone { get; set; }
}

// Provides the application's current date and time
public sealed class AppDateTimeProvider : IAppDateTimeProvider
{
    // Stores the selected time zone
    private readonly TimeZoneInfo? _timeZone;

    // Initializes the time provider with application settings
    public AppDateTimeProvider(IOptions<AppDateTimeOptions> options)
    {
        var timeZoneId = options.Value.TimeZoneId;
        // Uses the configured time zone if it is enabled and valid
        if (options.Value.UseConfiguredTimeZone &&
            !string.IsNullOrWhiteSpace(timeZoneId) &&
            !timeZoneId.Trim().Equals("Local", StringComparison.OrdinalIgnoreCase))
        {
            _timeZone = ResolveTimeZone(timeZoneId.Trim());
        }
    }

    // Gets the current date and time based on the selected time zone
    public DateTime Now => _timeZone is null
        ? DateTime.Now
        : DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _timeZone).DateTime, DateTimeKind.Unspecified);

    // Gets only the current date
    public DateTime Today => Now.Date;

    // Finds the correct time zone from available system time zones
    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        foreach (var candidate in Candidates(timeZoneId))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(candidate);
            }
            catch (TimeZoneNotFoundException)
            {
                // Continues checking other time zone options
            }
            catch (InvalidTimeZoneException)
            {
                // Continues checking if the time zone is invalid
            }
        }

        // Throws error if no matching time zone is found

        throw new InvalidOperationException($"The configured application time zone '{timeZoneId}' could not be found.");
    }

    // Provides possible time zone names for different operating systems
    private static IEnumerable<string> Candidates(string timeZoneId)
    {
        // Uses the original time zone value first
        yield return timeZoneId;

        // Supports Windows and Linux time zone name differences
        if (timeZoneId.Equals("Pacific Standard Time", StringComparison.OrdinalIgnoreCase))
            yield return "America/Los_Angeles";
        if (timeZoneId.Equals("America/Los_Angeles", StringComparison.OrdinalIgnoreCase))
            yield return "Pacific Standard Time";
        // Supports Singapore and Philippines time zone name differences
        if (timeZoneId.Equals("Singapore Standard Time", StringComparison.OrdinalIgnoreCase))
            yield return "Asia/Manila";
        if (timeZoneId.Equals("Asia/Manila", StringComparison.OrdinalIgnoreCase))
            yield return "Singapore Standard Time";
    }
}
