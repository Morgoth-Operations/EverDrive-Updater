using EverDriveUpdater.Helpers;
using EverDriveUpdater.Models;
using EverDriveUpdater.Options;
using EverDriveUpdater.Services;

namespace EverDriveUpdater;

internal static partial class Program
{
    private static int RunDevices()
    {
        CatalogService catalog = new CatalogService();

        Console.WriteLine($"{"ID",-11} {"TYPE",-4} {"NAME",-33} SYSTEM");

        foreach (Device device in catalog.Devices)
        {
            Console.WriteLine($"{device.id,-11} {device.type,-4} {device.name,-33} {device.system}");
        }

        return 0;
    }

    private static int RunStatus(StatusOptions options)
    {
        using Context context = CreateContext(options);
        Device device = ResolveDevice(context, options);

        PrintStatus(context, context.Installer.GetStatus(device, context.Releases.GetLatest(device)));

        return 0;
    }

    private static int RunUpdate(UpdateOptions options)
    {
        using Context context = CreateContext(options);
        Device device = ResolveDevice(context, options);

        if (options.NoBackup)
        {
            context.Settings.Config.backup_before_update = false;
        }

        Update(context, device, options.Release, options.Force, false);

        return 0;
    }

    private static int RunChangelog(ChangelogOptions options)
    {
        using Context context = CreateContext(options);
        Device device = ResolveDevice(context, options);

        PrintChangelog(context, device, options.Lines);

        return 0;
    }

    private static int RunReleases(ReleasesOptions options)
    {
        using Context context = CreateContext(options);
        Device device = ResolveDevice(context, options);

        PrintReleases(context, device);

        return 0;
    }

    private static void PrintReleases(Context context, Device device)
    {
        Console.WriteLine($"{device.name} firmware on {context.Settings.Config.base_url}{device.url}");

        foreach (Release release in context.Releases.GetReleases(device))
        {
            Console.WriteLine($"  v{release.Version,-9} {release.Modified}  {release.Size,6}  {release.FileName}");
        }
    }

    private static void PrintChangelog(Context context, Device device, int lines)
    {
        string[] all = context.Releases.GetChangelog(device).Split('\n');
        string[] shown = lines > 0 ? all.Take(lines).ToArray() : all;

        Console.WriteLine(string.Join(Environment.NewLine, shown).TrimEnd());

        if (shown.Length < all.Length)
        {
            Console.WriteLine($"... {all.Length - shown.Length} more lines. Show them all with: edupdate changelog -n 0");
        }
    }

    private static void PrintStatus(Context context, StatusResult status)
    {
        Device device = status.Device;
        string detail = string.IsNullOrEmpty(status.Detail) ? string.Empty : $" ({status.Detail})";

        Console.WriteLine();
        Console.WriteLine($"Device:    {device.name}  [{device.system}]");
        Console.WriteLine($"SD card:   {context.Root}");
        Console.WriteLine($"Newest:    v{status.Latest.Version}, released {status.Latest.Modified}");

        switch (status.State)
        {
            case UpdateState.UpToDate when device.IsEfu:
                Console.WriteLine($"Status:    v{status.Latest.Version} was {status.Detail}.");
                Console.WriteLine("           edupdate cannot read the version the cart itself runs: check Device Info in the cart menu.");
                break;

            case UpdateState.UpToDate:
                Console.WriteLine($"Status:    up to date{detail}");
                break;

            case UpdateState.Staged:
                Console.WriteLine($"Status:    {status.Detail}.");
                Console.WriteLine("           If you have not installed it yet, select that file in the cart menu.");
                break;

            case UpdateState.NotInstalled:
                Console.WriteLine($"Status:    not installed{detail}. Run 'edupdate update' to install v{status.Latest.Version}.");
                break;

            default:
                string current = status.InstalledVersion != null
                    ? $"v{status.InstalledVersion}"
                    : device.IsEfu ? "nothing from edupdate yet" : "an older or modified version";

                Console.WriteLine($"Status:    update available. On the SD card: {current}{detail}.");
                break;
        }
    }

    /// <summary>Installs a version (the newest when none is named). Returns true when the SD card was changed.</summary>
    private static bool Update(Context context, Device device, string version, bool force, bool confirm)
    {
        Release latest = context.Releases.GetLatest(device);
        Release target = string.IsNullOrWhiteSpace(version) ? latest : context.Releases.Find(device, version);

        if (target == latest && !force)
        {
            StatusResult status = context.Installer.GetStatus(device, latest);

            if (status.State is UpdateState.UpToDate or UpdateState.Staged)
            {
                PrintStatus(context, status);

                return false;
            }
        }

        if (VersionUtil.Compare(target.Version, latest.Version) < 0)
        {
            Console.WriteLine($"Note: v{target.Version} is older than the newest version, v{latest.Version}.");
        }

        string action = device.IsEfu
            ? $"Copy {target.FileName} to the SD card at {context.Root}?"
            : $"Install {device.name} v{target.Version} to the SD card at {context.Root}?";

        if (confirm && !Confirm(action))
        {
            Console.WriteLine("Nothing was changed.");

            return false;
        }

        InstallResult result = context.Installer.Install(device, target);

        // Remember the cart, so a card that started out blank needs --device only once.
        if (context.Settings.Config.device == Config.AUTO)
        {
            context.Settings.Config.device = device.id;
            context.Settings.Save();
        }

        Console.WriteLine();

        if (device.IsEfu)
        {
            Console.WriteLine($"Copied {target.FileName} to {result.StagedFile}");

            foreach (string removed in result.Removed)
            {
                Console.WriteLine($"Removed the older firmware file {removed}");
            }

            Console.WriteLine();
            Console.WriteLine("To finish: put the SD card in the cart, open the cart menu, and select");
            Console.WriteLine($"{target.FileName} to install it. Firmware and cores are updated together.");
        }
        else
        {
            Console.WriteLine($"Installed {device.name} v{target.Version}: " +
                              $"{result.Added} new, {result.Updated} updated, {result.Unchanged} unchanged.");

            if (result.Preserved.Count > 0)
            {
                Console.WriteLine($"Kept {result.Preserved.Count} file(s) from your preserve list: {string.Join(", ", result.Preserved)}");
            }

            if (result.BackupFile != null)
            {
                Console.WriteLine($"The replaced files were backed up to {result.BackupFile}");
            }
        }

        PrintNotes(device);

        return true;
    }

    private static void PrintNotes(Device device)
    {
        if (device.notes.Count == 0)
        {
            return;
        }

        Console.WriteLine();

        foreach (string note in device.notes)
        {
            Console.WriteLine("Note: " + note);
        }
    }
}
