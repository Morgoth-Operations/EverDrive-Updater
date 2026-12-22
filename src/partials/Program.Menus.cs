using EverDriveUpdater.Models;
using EverDriveUpdater.Options;

namespace EverDriveUpdater;

internal static partial class Program
{
    private static int RunMenu(MenuOptions options)
    {
        if (!Interactive)
        {
            // Nobody to answer a menu: do what the menu's first entry does.
            return RunUpdate(new UpdateOptions
            {
                InstallPath = options.InstallPath, Device = options.Device, AssumeYes = true
            });
        }

        Console.WriteLine($"EverDrive Updater v{VERSION}");

        using Context context = CreateContext(options);
        Device device = ResolveDevice(context, options);

        while (true)
        {
            Console.WriteLine();
            Console.WriteLine($"=== {device.name}  |  SD card: {context.Root} ===");
            Console.WriteLine("  1) Update firmware and cores");
            Console.WriteLine("  2) Check status");
            Console.WriteLine("  3) View changelog");
            Console.WriteLine("  4) Install a specific version");
            Console.WriteLine("  5) Change device");
            Console.WriteLine("  6) Settings");

            if (device.emulators.Count > 0)
            {
                Console.WriteLine("  7) Update emulators");
            }

            Console.WriteLine("  0) Exit");
            Console.Write("Choose: ");

            string input = Console.ReadLine();

            if (input == null)
            {
                return 0;
            }

            try
            {
                switch (input.Trim())
                {
                    case "1":
                        Update(context, device, null, false, true);
                        break;

                    case "2":
                        PrintStatus(context, context.Installer.GetStatus(device, context.Releases.GetLatest(device)));
                        break;

                    case "3":
                        PrintChangelog(context, device, 40);
                        break;

                    case "4":
                        InstallSpecificVersion(context, device);
                        break;

                    case "5":
                        device = PickDevice(context, new List<Device>()) ?? device;
                        break;

                    case "6":
                        SettingsMenu(context);
                        break;

                    case "7" when device.emulators.Count > 0:
                        UpdateEmulators(context, device, new EmulatorsOptions(), true);
                        break;

                    case "0":
                    case "q":
                    case "exit":
                        return 0;

                    default:
                        Console.WriteLine("Enter a number from the menu.");
                        break;
                }
            }
            catch (UserException e)
            {
                // Keep the menu open: a failed download should not close the program.
                Console.WriteLine("Error: " + e.Message);
            }
        }
    }

    private static void InstallSpecificVersion(Context context, Device device)
    {
        List<Release> releases = context.Releases.GetReleases(device);
        int choice = Choose($"Which {device.name} version?",
            releases.Select(r => $"v{r.Version,-9} {r.Modified}").ToList());

        if (choice >= 0)
        {
            Update(context, device, releases[choice].Version, true, true);
        }
    }

    private static void SettingsMenu(Context context)
    {
        Config config = context.Settings.Config;

        while (true)
        {
            string efuFolder = string.IsNullOrEmpty(config.efu_folder) ? "SD card root" : config.efu_folder;

            Console.WriteLine();
            Console.WriteLine("=== Settings ===");
            Console.WriteLine($"  1) Back up replaced files before an update: {(config.backup_before_update ? "on" : "off")}");
            Console.WriteLine($"  2) Remove the older .efu file after copying a new one: {(config.delete_old_firmware_files ? "on" : "off")}");
            Console.WriteLine($"  3) Folder for .efu files: {efuFolder}");
            Console.WriteLine($"  4) Include emulators not confirmed to work with the cart: {(config.experimental_emulators ? "on" : "off")}");
            Console.WriteLine("  0) Back");
            Console.Write("Choose: ");

            switch (Console.ReadLine()?.Trim())
            {
                case "1":
                    config.backup_before_update = !config.backup_before_update;
                    break;

                case "2":
                    config.delete_old_firmware_files = !config.delete_old_firmware_files;
                    break;

                case "3":
                    Console.Write("Folder on the SD card (blank for the root): ");
                    config.efu_folder = Console.ReadLine()?.Trim().Trim('/', '\\') ?? string.Empty;
                    break;

                case "4":
                    config.experimental_emulators = !config.experimental_emulators;
                    break;

                case "0":
                case "":
                case null:
                    return;

                default:
                    Console.WriteLine("Enter a number from the menu.");
                    continue;
            }

            context.Settings.Save();
        }
    }
}
