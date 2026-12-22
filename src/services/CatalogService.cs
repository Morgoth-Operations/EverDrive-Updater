using System.Reflection;
using System.Text.RegularExpressions;
using EverDriveUpdater.Helpers;
using EverDriveUpdater.Models;
using Newtonsoft.Json;

namespace EverDriveUpdater.Services;

/// <summary>
/// The list of supported carts. A devices.json placed beside the settings file replaces the
/// built-in list, so a new cart can be added without waiting for a new release.
/// </summary>
public class CatalogService
{
    public const string FILENAME = "devices.json";

    public List<Device> Devices { get; }
    public string Source { get; }

    public CatalogService(string overrideDirectory = null)
    {
        string overrideFile = overrideDirectory == null ? null : Path.Combine(overrideDirectory, FILENAME);

        if (overrideFile != null && File.Exists(overrideFile))
        {
            this.Devices = Parse(File.ReadAllText(overrideFile));
            this.Source = overrideFile;
        }
        else
        {
            using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(FILENAME);
            using StreamReader reader = new StreamReader(stream!);

            this.Devices = Parse(reader.ReadToEnd());
            this.Source = "built-in";
        }
    }

    public Device Find(string id)
    {
        return this.Devices.FirstOrDefault(d => string.Equals(d.id, id, StringComparison.OrdinalIgnoreCase));
    }

    public Device Get(string id)
    {
        return this.Find(id) ?? throw new UserException(
            $"Unknown device '{id}'. Run 'edupdate devices' to list the supported ones.");
    }

    private static void ValidateEmulator(Device device, Emulator emulator)
    {
        string where = $"{FILENAME}: emulator '{emulator.id}' of '{device.id}'";

        if (string.IsNullOrWhiteSpace(emulator.id) || string.IsNullOrWhiteSpace(emulator.file) ||
            string.IsNullOrWhiteSpace(emulator.asset) || emulator.install == null || emulator.install.Count == 0)
        {
            throw new UserException($"{where} needs id, repo, asset, file and install.");
        }

        if (!Regex.IsMatch(emulator.repo ?? string.Empty, @"^[\w.-]+/[\w.-]+$"))
        {
            throw new UserException($"{where} needs a repo written as owner/name.");
        }

        if (!PathHelper.IsSafeRelative(device.emulator_folder) ||
            emulator.install.Any(name => !PathHelper.IsSafeRelative(name) || name.Contains('/') || name.Contains('\\')))
        {
            throw new UserException($"{where} needs an emulator_folder on the SD card and plain file names to install.");
        }

        try
        {
            _ = new Regex(emulator.asset);
        }
        catch (ArgumentException e)
        {
            throw new UserException($"{where} has an asset pattern that is not a valid regex: {e.Message}");
        }
    }

    public static List<Device> Parse(string json)
    {
        List<Device> devices;

        try
        {
            devices = JsonConvert.DeserializeObject<List<Device>>(json) ?? new List<Device>();
        }
        catch (JsonException e)
        {
            throw new UserException($"{FILENAME} is not valid: {e.Message}");
        }

        foreach (Device device in devices)
        {
            if (string.IsNullOrWhiteSpace(device.id) || string.IsNullOrWhiteSpace(device.url) ||
                string.IsNullOrWhiteSpace(device.pattern) || string.IsNullOrWhiteSpace(device.system_folder))
            {
                throw new UserException($"{FILENAME}: device '{device.id}' needs id, url, pattern and system_folder.");
            }

            if (device.type != Device.TYPE_ZIP && device.type != Device.TYPE_EFU)
            {
                throw new UserException($"{FILENAME}: device '{device.id}' has type '{device.type}'. Use 'zip' or 'efu'.");
            }

            try
            {
                if (new Regex(device.pattern).GetGroupNumbers().Length < 2)
                {
                    throw new UserException($"{FILENAME}: the pattern of '{device.id}' needs a group that captures the version.");
                }
            }
            catch (ArgumentException e)
            {
                throw new UserException($"{FILENAME}: the pattern of '{device.id}' is not a valid regex: {e.Message}");
            }

            device.detect ??= new List<string>();
            device.notes ??= new List<string>();
            device.emulators ??= new List<Emulator>();

            foreach (Emulator emulator in device.emulators)
            {
                ValidateEmulator(device, emulator);
            }
        }

        return devices;
    }
}
