using CommandLine;

namespace EverDriveUpdater.Options;

public class BaseOptions
{
    [Option('p', "path", HelpText = "Path to the EverDrive SD card. Defaults to the folder edupdate is in, then to a mounted EverDrive SD card.")]
    public string InstallPath { get; set; }

    [Option('d', "device", HelpText = "Device id (see 'edupdate devices'). Defaults to the saved device, then to what the SD card looks like.")]
    public string Device { get; set; }

    [Option('y', "yes", HelpText = "Never prompt: assume the default answer. For scripts and unattended runs.")]
    public bool AssumeYes { get; set; }
}

[Verb("menu", isDefault: true, HelpText = "Interactive menu (the default)")]
public class MenuOptions : BaseOptions { }

[Verb("update", HelpText = "Install the newest firmware and cores on the SD card")]
public class UpdateOptions : BaseOptions
{
    [Option('r', "release", HelpText = "Install this version instead of the newest one, for example 3.10")]
    public string Release { get; set; }

    [Option('f', "force", HelpText = "Install even when the SD card is already up to date")]
    public bool Force { get; set; }

    [Option("no-backup", HelpText = "Do not back up the files that the update replaces")]
    public bool NoBackup { get; set; }
}

[Verb("status", HelpText = "Show what is on the SD card and what is available")]
public class StatusOptions : BaseOptions { }

[Verb("changelog", HelpText = "Show Krikzz's changelog for the device")]
public class ChangelogOptions : BaseOptions
{
    [Option('n', "lines", Default = 40, HelpText = "Number of lines to show. 0 shows everything.")]
    public int Lines { get; set; }
}

[Verb("releases", HelpText = "List every firmware version available for the device")]
public class ReleasesOptions : BaseOptions { }

[Verb("emulators", HelpText = "Install or update the emulators the cart uses for other systems")]
public class EmulatorsOptions : BaseOptions
{
    [Option('c', "check", HelpText = "Only show what is installed and what is available")]
    public bool Check { get; set; }

    [Option('e', "emulator", HelpText = "Act on this emulator only, for example goomba")]
    public string Emulator { get; set; }

    [Option('x', "experimental", HelpText = "Include emulators that are not confirmed to work with the cart")]
    public bool Experimental { get; set; }

    [Option('f', "force", HelpText = "Install even when the emulator is already up to date")]
    public bool Force { get; set; }
}

[Verb("devices", HelpText = "List the supported EverDrive carts")]
public class DevicesOptions { }
