using Microsoft.Extensions.Options;

namespace RMJHR_Gym_Management_System.Services;

public sealed class AppDateTimeOptions
{
    public string? TimeZoneId { get; set; }
    public bool UseConfiguredTimeZone { get; set; }
}

public sealed class AppDateTimeProvider : IAppDateTimeProvider
{
    private readonly TimeZoneInfo? _timeZone;

    public AppDateTimeProvider(IOptions<AppDateTimeOptions> options)
    {
        var timeZoneId = options.Value.TimeZoneId;
        if (options.Value.UseConfiguredTimeZone &&
            !string.IsNullOrWhiteSpace(timeZoneId) &&
            !timeZoneId.Trim().Equals("Local", StringComparison.OrdinalIgnoreCase))
        {
            _timeZone = ResolveTimeZone(timeZoneId.Trim());
        }
    }

    public DateTime Now => _timeZone is null
        ? DateTime.Now
        : DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _timeZone).DateTime, DateTimeKind.Unspecified);

    public DateTime Today => Now.Date;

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
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        throw new InvalidOperationException($"The configured application time zone '{timeZoneId}' could not be found.");
    }

    private static IEnumerable<string> Candidates(string timeZoneId)
    {
        yield return timeZoneId;

        if (timeZoneId.Equals("Pacific Standard Time", StringComparison.OrdinalIgnoreCase))
            yield return "America/Los_Angeles";
        if (timeZoneId.Equals("America/Los_Angeles", StringComparison.OrdinalIgnoreCase))
            yield return "Pacific Standard Time";

        if (timeZoneId.Equals("Singapore Standard Time", StringComparison.OrdinalIgnoreCase))
            yield return "Asia/Manila";
        if (timeZoneId.Equals("Asia/Manila", StringComparison.OrdinalIgnoreCase))
            yield return "Singapore Standard Time";
    }
}
