using System.Globalization;

namespace DavinciHub.Core.Infrastructure;

public static class Format
{
    public static string Bytes(long bytes)
    {
        string[] units = Loc.Language == AppLanguage.Russian
            ? ["Б", "КБ", "МБ", "ГБ", "ТБ"]
            : ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return Number(value, unit < 2 ? 0 : value >= 100 ? 0 : value >= 10 ? 1 : 2) + "\u00A0" + units[unit];
    }

    public static string Number(double value, int decimals)
    {
        var text = value.ToString("F" + decimals, CultureInfo.InvariantCulture);
        return Loc.Language == AppLanguage.Russian ? text.Replace('.', ',') : text;
    }

    public static string Duration(TimeSpan time)
    {
        if (time.TotalSeconds < 60)
            return Number(time.TotalSeconds, 1) + Loc.T("\u00A0с", "\u00A0s");
        return Loc.T($"{(int)time.TotalMinutes}\u00A0мин {time.Seconds}\u00A0с", $"{(int)time.TotalMinutes}\u00A0min {time.Seconds}\u00A0s");
    }

    /// <summary>A running clock: 4:07.</summary>
    public static string Clock(TimeSpan time) => $"{(int)time.TotalMinutes}:{time.Seconds:00}";

    public static string Date(DateTimeOffset date) => date.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
