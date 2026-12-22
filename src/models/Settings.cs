namespace EverDriveUpdater.Models;

public class Settings
{
    public Config config { get; set; } = new();

    /// <summary>What this tool last put on the SD card, keyed by device id.</summary>
    public SortedDictionary<string, InstalledInfo> installed { get; set; } = new();

    /// <summary>Emulators this tool installed, keyed by "device:emulator".</summary>
    public SortedDictionary<string, InstalledInfo> emulators { get; set; } = new();
}

public class Config
{
    public const string AUTO = "auto";

    /// <summary>A device id from devices.json, or "auto" to detect it from the SD card.</summary>
    public string device { get; set; } = AUTO;

    /// <summary>Folder on the SD card that .efu files are copied to. Empty means the root.</summary>
    public string efu_folder { get; set; } = "";

    public bool backup_before_update { get; set; } = true;
    public bool delete_old_firmware_files { get; set; } = true;

    /// <summary>Also install emulators that are not confirmed to work with the cart.</summary>
    public bool experimental_emulators { get; set; }
    public string base_url { get; set; } = "https://krikzz.com/pub/support/";

    /// <summary>Glob patterns, relative to the SD card root, for files an update must never overwrite.</summary>
    public List<string> preserve { get; set; } = new();
}

public class InstalledInfo
{
    public string version { get; set; }
    public string file { get; set; }
    public string date { get; set; }
}
