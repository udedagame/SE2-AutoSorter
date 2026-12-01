using System.Text.Json;

namespace AutoSorter;

/// <summary>AutoSorter.json next to the DLL (restart the game after editing). Plain data, no game types.</summary>
public sealed class Settings
{
    /// <summary>The settings in effect; replaced once when the plugin installs.</summary>
    internal static Settings Current { get; set; } = new();

    /// <summary>Master switch for the whole plugin.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>The sort button in the terminal's inventory lists.</summary>
    public bool ManualButton { get; set; } = true;
    /// <summary>The old background sorter (every IntervalSeconds). Off by default since 0.3.0.</summary>
    public bool AutoSort { get; set; }
    /// <summary>Pause between button transfers, ms.</summary>
    public int StepDelayMs { get; set; } = 50;
    /// <summary>How long to wait for the game to confirm and show one transfer, ms.</summary>
    public int TransferTimeoutMs { get; set; } = 5000;
    /// <summary>Safety cap for one press of the button.</summary>
    public int MaxTransfersPerPress { get; set; } = 500;
    public double IntervalSeconds { get; set; } = 2;
    public int MaxTransferAttempts { get; set; } = 64;
    public int MaxItemChecks { get; set; } = 256;
    public int SoftTimeBudgetMs { get; set; } = 10;
    public bool DryRun { get; set; }

    public void Validate()
    {
        if (!double.IsFinite(IntervalSeconds) || IntervalSeconds < 0.5 || IntervalSeconds > 60)
            throw new InvalidDataException("IntervalSeconds must be 0.5..60");
        if (MaxTransferAttempts < 1 || MaxTransferAttempts > 1024 || MaxItemChecks < 1 || MaxItemChecks > 4096
            || SoftTimeBudgetMs < 1 || SoftTimeBudgetMs > 100)
            throw new InvalidDataException("Invalid work budget in AutoSorter.json");
        if (StepDelayMs < 16 || StepDelayMs > 2000 || TransferTimeoutMs < 500 || TransferTimeoutMs > 60000
            || MaxTransfersPerPress < 1 || MaxTransfersPerPress > 10000)
            throw new InvalidDataException("Invalid button settings in AutoSorter.json");
    }

    public static Settings Load(string directory)
    {
        var path = Path.Combine(directory, "AutoSorter.json");
        Settings settings;
        if (File.Exists(path))
            settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), new JsonSerializerOptions
            { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })
                ?? throw new InvalidDataException("Empty settings");
        else
        {
            settings = new Settings();
            try { File.WriteAllText(path, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true })); }
            catch { /* read-only folder: defaults still apply */ }
        }
        settings.Validate();
        return settings;
    }
}
