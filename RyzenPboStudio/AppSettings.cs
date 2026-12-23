using System.Text.Json;
using System.Text.Json.Serialization;

namespace RyzenPboStudio;

/// <summary>profiles\settings.json: options from the settings dialog. Boot-apply stays in autostart.json.</summary>
internal sealed class AppSettings
{
    [JsonPropertyName("language")] public string Language { get; set; } = "auto";
    [JsonPropertyName("auto_check_update")] public bool AutoCheckUpdate { get; set; } = true;
    [JsonPropertyName("monitor_interval_ms")] public int MonitorIntervalMs { get; set; } = 500;
    [JsonPropertyName("confirm_exit")] public bool ConfirmExit { get; set; }
    /// <summary>Closing the window hides it to the tray; Exit in the tray menu quits.</summary>
    [JsonPropertyName("close_to_tray")] public bool CloseToTray { get; set; }
    /// <summary>A logon autostart stays in the tray instead of showing the window.</summary>
    [JsonPropertyName("background_start")] public bool BackgroundStart { get; set; }
    /// <summary>Test, recovery and boot-apply prompts are logged instead of shown, and their questions take a fixed answer.</summary>
    [JsonPropertyName("expert_mode")] public bool ExpertMode { get; set; }
    /// <summary>AI control level. Write is granted per session: it is saved as Read.</summary>
    [JsonIgnore] public AiLevel SavedAiLevel
    {
        get => AiControl switch { "read" => AiLevel.Read, "test" => AiLevel.Test, _ => AiLevel.Off };
        set => AiControl = value switch { AiLevel.Off => null, AiLevel.Test => "test", _ => "read" };
    }
    [JsonPropertyName("ai_control"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AiControl { get; set; }
    /// <summary>Hidden easter egg: reveals the PBO page Write to BIOS button after the two-stage unlock.</summary>
    [JsonPropertyName("pbo_bios_unlocked"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PboBiosUnlocked { get; set; }
    /// <summary>Window center [x, y] at the last close; the next launch opens on that screen.</summary>
    [JsonPropertyName("window_center"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? WindowCenter { get; set; }
    /// <summary>Window size as a multiple of the default size, set by dragging the window border; 0 is the default size.</summary>
    [JsonPropertyName("window_zoom"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float WindowZoom { get; set; }

    /// <summary>Range of the monitor sampling window entered in the settings dialog.</summary>
    public const int MinMonitorIntervalMs = 100, MaxMonitorIntervalMs = 10000;

    public static AppSettings Current { get; private set; } = new();

    private static string FilePath => Path.Combine(Workspace.ProfilesDir, "settings.json");

    /// <summary>Loads the settings and applies the language; called once at startup before any UI text is built.</summary>
    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { Current = new(); }
        Current.MonitorIntervalMs = Math.Clamp(Current.MonitorIntervalMs, MinMonitorIntervalMs, MaxMonitorIntervalMs);
        L.Init(Current.Language);
    }

    public bool Save()
    {
        try
        {
            DurableIO.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to save settings.json: {0}", e.Message), "WARN");
            return false;
        }
    }
}
