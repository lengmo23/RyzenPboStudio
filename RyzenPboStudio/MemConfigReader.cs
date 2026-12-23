using System.Globalization;

namespace RyzenPboStudio;

/// <summary>Reads voltages of memory settings; config files and presets are read by the Memory OC module.</summary>
internal static class MemConfigReader
{
    /// <summary>A voltage typed as volts or millivolts, "1.43" or "1430".</summary>
    public static int? Millivolts(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && d > 0 && d < 10000
            ? (int)Math.Round(d >= 10 ? d : d * 1000) : null;
}
