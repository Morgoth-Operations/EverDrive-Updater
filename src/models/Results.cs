namespace EverDriveUpdater.Models;

public enum UpdateState
{
    /// <summary>Nothing from the package is on the SD card yet.</summary>
    NotInstalled,

    UpdateAvailable,
    UpToDate,

    /// <summary>EFU carts only: the newest file is on the SD card, waiting to be installed from the cart menu.</summary>
    Staged
}

public class StatusResult
{
    public Device Device { get; set; }
    public Release Latest { get; set; }

    /// <summary>Null when the SD card holds something this tool cannot put a version number on.</summary>
    public string InstalledVersion { get; set; }

    public UpdateState State { get; set; }
    public string Detail { get; set; }
}

public class EmulatorStatus
{
    public Emulator Emulator { get; set; }
    public EmulatorRelease Latest { get; set; }
    public UpdateState State { get; set; }

    /// <summary>The release this tool installed, when it differs from the newest.</summary>
    public string InstalledTag { get; set; }
}

public class InstallResult
{
    public int Added { get; set; }
    public int Updated { get; set; }
    public int Unchanged { get; set; }
    public List<string> Preserved { get; } = new();
    public List<string> Removed { get; } = new();
    public string BackupFile { get; set; }
    public string StagedFile { get; set; }
}

public class PackageComparison
{
    public int Same { get; set; }
    public int Different { get; set; }
    public int Missing { get; set; }

    public bool Matches => this.Different == 0 && this.Missing == 0 && this.Same > 0;
    public bool NothingInstalled => this.Same == 0 && this.Different == 0;
}
