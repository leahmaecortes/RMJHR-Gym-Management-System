namespace RMJHR_Gym_Management_System.Services;

internal static class StockNumberGenerator
{
    public const string PrefixCode = "STK";

    public static string Prefix(int year) => $"{PrefixCode}-{year}-";

    public static bool IsValid(string stockNumber, int year)
    {
        var prefix = Prefix(year);
        return stockNumber.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            stockNumber.Length == prefix.Length + 6 &&
            stockNumber[prefix.Length..].All(char.IsDigit);
    }

    public static string Next(int year, IEnumerable<string> existingStockNumbers)
    {
        var prefix = Prefix(year);
        var used = existingStockNumbers
            .Where(item => !string.IsNullOrWhiteSpace(item) && item.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(item => int.TryParse(item[prefix.Length..], out var number) ? number : 0)
            .Where(number => number > 0)
            .ToHashSet();

        var next = used.DefaultIfEmpty(0).Max() + 1;
        while (used.Contains(next)) next++;
        return $"{prefix}{next:D6}";
    }
}
