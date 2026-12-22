namespace EverDriveUpdater.Models;

/// <summary>One firmware file found on the server.</summary>
public class Release
{
    public string Version { get; set; }
    public string FileName { get; set; }
    public string Url { get; set; }
    public string Modified { get; set; }
    public string Size { get; set; }

    public override string ToString() => $"v{this.Version}";
}

/// <summary>One emulator release found on GitHub.</summary>
public class EmulatorRelease
{
    public string Tag { get; set; }
    public string Published { get; set; }
    public string AssetName { get; set; }
    public string Url { get; set; }
}
