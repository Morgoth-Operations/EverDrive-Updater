namespace EverDriveUpdater.Models;

/// <summary>A third-party emulator, downloaded from its author's GitHub releases.</summary>
public class Emulator
{
    public string id { get; set; }
    public string name { get; set; }
    public string systems { get; set; }

    /// <summary>GitHub repository, as "owner/name".</summary>
    public string repo { get; set; }

    /// <summary>Regex for the release asset (a ZIP) to download.</summary>
    public string asset { get; set; }

    /// <summary>Name of the emulator file inside that ZIP.</summary>
    public string file { get; set; }

    /// <summary>Names to install it under. The cart picks an emulator by the ROM's extension.</summary>
    public List<string> install { get; set; } = new();

    /// <summary>Accept releases that the author marked as pre-release.</summary>
    public bool prerelease { get; set; }

    /// <summary>Not confirmed to work with the cart. Installed only when asked for.</summary>
    public bool experimental { get; set; }
}

/// <summary>One EverDrive product line, as described in devices.json.</summary>
public class Device
{
    public const string TYPE_ZIP = "zip";
    public const string TYPE_EFU = "efu";

    public string id { get; set; }
    public string name { get; set; }
    public string system { get; set; }

    /// <summary>"zip": a system folder that is copied to the SD card. "efu": one file installed from the cart menu.</summary>
    public string type { get; set; }

    /// <summary>Directory on the firmware server, relative to the base URL.</summary>
    public string url { get; set; }

    /// <summary>Regex matched against file names in that directory. Group 1 is the version.</summary>
    public string pattern { get; set; }

    public string changelog { get; set; }
    public string system_folder { get; set; }

    /// <summary>Paths that all exist on an SD card used with this cart.</summary>
    public List<string> detect { get; set; } = new();

    public List<string> notes { get; set; } = new();

    /// <summary>Folder on the SD card that the cart loads emulators from.</summary>
    public string emulator_folder { get; set; }

    /// <summary>Third-party emulators the cart can launch ROMs of other systems with.</summary>
    public List<Emulator> emulators { get; set; } = new();

    public bool IsEfu => string.Equals(this.type, TYPE_EFU, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $"{this.name} ({this.id})";
}
