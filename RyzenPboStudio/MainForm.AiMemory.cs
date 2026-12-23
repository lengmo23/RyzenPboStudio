using System.Text.Json;

namespace RyzenPboStudio;

/// <summary>MCP control of the MEMORY page, which the Memory OC module implements: reads it and fills in targets. Writing to the
/// BIOS stays with the user.</summary>
internal sealed partial class MainForm
{
    private IMemoryOcPage MemPage => _memOcPage ?? throw new AiException("no_data", "The memory cannot be read.");

    /// <summary>The module returns finished JSON, as its own types are obfuscated.</summary>
    private static object MemJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private async Task<object> AiMemoryAsync() => MemJson(await MemPage.AiReadAsync());

    private object AiMemoryPresets() => MemJson(MemPage.AiListPresets());

    private async Task<object> AiFillMemoryAsync(MemFillParams p)
    {
        AiGuard.CheckMemory(p);
        var values = (p.Values ?? new()).Select(v => (v.Function!, v.Value!)).ToList();
        return MemJson(await MemPage.AiFillAsync(p.Profile, p.Preset, p.Config, values, p.ConfirmHighVoltage == true));
    }
}
