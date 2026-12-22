using EverDriveUpdater.Helpers;
using EverDriveUpdater.Models;
using Newtonsoft.Json;

namespace EverDriveUpdater.Services;

public class SettingsService
{
    public const string FILENAME = "edupdate_settings.json";

    private readonly Settings settings;
    private readonly string file;

    public Config Config => this.settings.config;
    public SortedDictionary<string, InstalledInfo> Installed => this.settings.installed;

    public SettingsService(string directory)
    {
        this.file = Path.Combine(directory, FILENAME);

        if (File.Exists(this.file))
        {
            try
            {
                this.settings = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(this.file));
            }
            catch (JsonException e)
            {
                throw new UserException($"{this.file} is not valid JSON ({e.Message}). Fix or delete it and run again.");
            }
        }

        this.settings ??= new Settings();
        this.settings.config ??= new Config();
        this.settings.config.preserve ??= new List<string>();
        this.settings.installed ??= new SortedDictionary<string, InstalledInfo>();
        this.settings.emulators ??= new SortedDictionary<string, InstalledInfo>();
    }

    public static bool ExistsIn(string directory) => File.Exists(Path.Combine(directory, FILENAME));

    public InstalledInfo GetInstalled(string deviceId)
    {
        return this.settings.installed.TryGetValue(deviceId, out InstalledInfo info) ? info : null;
    }

    public void SetInstalled(string deviceId, string version, string fileName)
    {
        this.settings.installed[deviceId] = new InstalledInfo
        {
            version = version,
            file = fileName,
            date = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        };
        this.Save();
    }

    public InstalledInfo GetEmulator(string deviceId, string emulatorId)
    {
        return this.settings.emulators.TryGetValue($"{deviceId}:{emulatorId}", out InstalledInfo info) ? info : null;
    }

    public void SetEmulator(string deviceId, string emulatorId, string version, string fileName)
    {
        this.settings.emulators[$"{deviceId}:{emulatorId}"] = new InstalledInfo
        {
            version = version,
            file = fileName,
            date = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        };
        this.Save();
    }

    public void Save()
    {
        File.WriteAllText(this.file, JsonConvert.SerializeObject(this.settings, Formatting.Indented));
        PathHelper.RemoveAppleDouble(this.file);
    }
}
