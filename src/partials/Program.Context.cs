using EverDriveUpdater.Models;
using EverDriveUpdater.Options;
using EverDriveUpdater.Services;

namespace EverDriveUpdater;

internal static partial class Program
{
    /// <summary>Everything a command needs once the SD card has been found.</summary>
    private sealed class Context : IDisposable
    {
        public string Root { get; init; }
        public SettingsService Settings { get; init; }
        public CatalogService Catalog { get; init; }
        public DetectionService Detection { get; init; }
        public ReleaseService Releases { get; init; }
        public InstallService Installer { get; init; }
        public EmulatorService Emulators { get; init; }

        public void Dispose() => this.Installer.Dispose();
    }

    private static bool Interactive => !AssumeYes && !Console.IsInputRedirected;

    private static Context CreateContext(BaseOptions options)
    {
        string root = ResolveRoot(options);
        SettingsService settings = new SettingsService(root);
        CatalogService catalog = new CatalogService(root);

        InstallService installer = new InstallService(settings, root) { Log = Console.WriteLine };

        return new Context
        {
            Root = root,
            Settings = settings,
            Catalog = catalog,
            Detection = new DetectionService(catalog),
            Releases = new ReleaseService(settings.Config.base_url),
            Installer = installer,
            Emulators = new EmulatorService(settings, installer)
        };
    }

    /// <summary>
    /// The SD card: --path, else the folder edupdate is in when that is an EverDrive SD card,
    /// else the one mounted drive that looks like an EverDrive SD card.
    /// </summary>
    private static string ResolveRoot(BaseOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.InstallPath))
        {
            string path = Path.GetFullPath(options.InstallPath);

            if (!Directory.Exists(path))
            {
                throw new UserException($"The path does not exist: {path}");
            }

            return path;
        }

        DetectionService detection = new DetectionService(new CatalogService());
        string own = Path.GetDirectoryName(Environment.ProcessPath) ?? Directory.GetCurrentDirectory();

        if (SettingsService.ExistsIn(own) || detection.Detect(own).Count > 0)
        {
            return own;
        }

        List<string> drives = detection.ScanDrives();

        if (drives.Count == 1)
        {
            Console.WriteLine($"Found an EverDrive SD card at {drives[0]}");

            return drives[0];
        }

        if (Interactive)
        {
            if (drives.Count > 1)
            {
                int choice = Choose("More than one EverDrive SD card is mounted. Which one?", drives);

                if (choice >= 0)
                {
                    return drives[choice];
                }
            }
            else
            {
                Console.WriteLine("No EverDrive SD card was found.");
            }

            return AskForRoot() ?? throw new UserException("No SD card path was given.");
        }

        throw new UserException(drives.Count > 1
            ? $"More than one EverDrive SD card is mounted ({string.Join(", ", drives)}). Pick one with --path."
            : "No EverDrive SD card was found. Give its location with --path.");
    }

    private static string AskForRoot()
    {
        while (true)
        {
            Console.Write("Path to the SD card (blank to cancel): ");

            string input = Console.ReadLine()?.Trim().Trim('"', '\'');

            if (string.IsNullOrEmpty(input))
            {
                return null;
            }

            if (Directory.Exists(input))
            {
                return Path.GetFullPath(input);
            }

            Console.WriteLine("That folder does not exist.");
        }
    }

    /// <summary>The cart: --device, else the saved device, else what the SD card looks like.</summary>
    private static Device ResolveDevice(Context context, BaseOptions options)
    {
        Config config = context.Settings.Config;

        if (!string.IsNullOrWhiteSpace(options.Device))
        {
            return context.Catalog.Get(options.Device);
        }

        if (!string.IsNullOrWhiteSpace(config.device) && config.device != Config.AUTO)
        {
            return context.Catalog.Get(config.device);
        }

        List<Device> detected = context.Detection.Detect(context.Root);

        if (detected.Count == 1 && !Interactive)
        {
            Console.WriteLine($"Detected {detected[0].name} from the files on the SD card.");

            return detected[0];
        }

        if (Interactive)
        {
            // Detection is a best guess, so the first time a card is seen the user confirms it.
            // The answer is saved, which is why this is asked only once per card.
            if (detected.Count == 1)
            {
                Console.WriteLine($"The SD card at {context.Root} looks like it belongs to: {detected[0].name}");

                if (Confirm("Is that the cart you are updating?"))
                {
                    SaveDevice(context, detected[0]);

                    return detected[0];
                }

                detected = new List<Device>();
            }

            Device picked = PickDevice(context, detected);

            if (picked != null)
            {
                return picked;
            }
        }

        throw new UserException(detected.Count > 1
            ? $"The SD card could belong to more than one cart ({string.Join(", ", detected.Select(d => d.id))}). Pick one with --device."
            : $"No cart was chosen for {context.Root}. Pick one with --device (see 'edupdate devices').");
    }

    private static Device PickDevice(Context context, List<Device> candidates)
    {
        List<Device> list = candidates.Count > 1 ? candidates : context.Catalog.Devices;
        string question = candidates.Count > 1
            ? "The SD card could belong to more than one cart. Which one do you have?"
            : "Which EverDrive do you have?";

        int choice = Choose(question, list.Select(d => $"{d.name}  [{d.system}]").ToList());

        if (choice < 0)
        {
            return null;
        }

        SaveDevice(context, list[choice]);

        return list[choice];
    }

    private static void SaveDevice(Context context, Device device)
    {
        context.Settings.Config.device = device.id;
        context.Settings.Save();
        Console.WriteLine($"Saved {device.name} as the device for this SD card.");
    }

    /// <summary>Numbered list prompt. Returns the index chosen, or -1 when cancelled.</summary>
    private static int Choose(string question, IList<string> choices)
    {
        Console.WriteLine();
        Console.WriteLine(question);

        for (int i = 0; i < choices.Count; i++)
        {
            Console.WriteLine($"  {i + 1,2}) {choices[i]}");
        }

        while (true)
        {
            Console.Write("Number (blank to cancel): ");

            string input = Console.ReadLine()?.Trim();

            if (string.IsNullOrEmpty(input))
            {
                return -1;
            }

            if (int.TryParse(input, out int number) && number >= 1 && number <= choices.Count)
            {
                return number - 1;
            }

            Console.WriteLine($"Enter a number from 1 to {choices.Count}.");
        }
    }

    private static bool Confirm(string question, bool defaultAnswer = true)
    {
        if (!Interactive)
        {
            return defaultAnswer;
        }

        while (true)
        {
            Console.Write($"{question} [{(defaultAnswer ? "Y/n" : "y/N")}] ");

            string input = Console.ReadLine()?.Trim().ToLowerInvariant();

            if (string.IsNullOrEmpty(input))
            {
                return defaultAnswer;
            }

            if (input is "y" or "yes" or "n" or "no")
            {
                return input[0] == 'y';
            }

            // Anything else is a slip, not a "no": ask again.
            Console.WriteLine("Answer y or n.");
        }
    }
}
