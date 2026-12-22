using System.Text.RegularExpressions;
using EverDriveUpdater.Helpers;
using EverDriveUpdater.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EverDriveUpdater.Services;

/// <summary>
/// Installs the third-party emulators a cart uses to launch ROMs of other systems. Each one is
/// downloaded from its author's GitHub releases; none are bundled with this tool.
/// </summary>
public class EmulatorService
{
    internal const string API_URL = "https://api.github.com/repos/{0}/releases?per_page=20";

    private readonly SettingsService settings;
    private readonly InstallService installer;
    private readonly Dictionary<string, EmulatorRelease> cache = new();

    public EmulatorService(SettingsService settings, InstallService installer)
    {
        this.settings = settings;
        this.installer = installer;
    }

    /// <summary>The emulators to act on: experimental ones only when asked for.</summary>
    public List<Emulator> Select(Device device, bool includeExperimental, string onlyId = null)
    {
        if (!string.IsNullOrWhiteSpace(onlyId))
        {
            Emulator one = device.emulators.FirstOrDefault(e => string.Equals(e.id, onlyId, StringComparison.OrdinalIgnoreCase));

            return one != null ? new List<Emulator> { one } : throw new UserException(
                $"{device.name} has no emulator '{onlyId}'. Available: {string.Join(", ", device.emulators.Select(e => e.id))}");
        }

        return device.emulators
            .Where(e => !e.experimental || includeExperimental || this.settings.Config.experimental_emulators)
            .ToList();
    }

    public EmulatorRelease GetLatest(Emulator emulator)
    {
        if (!this.cache.TryGetValue(emulator.repo, out EmulatorRelease release))
        {
            string json;

            try
            {
                json = HttpHelper.Instance.GetString(string.Format(API_URL, emulator.repo));
            }
            catch (UserException e) when (e.Message.Contains("403") || e.Message.Contains("429"))
            {
                throw new UserException("GitHub is limiting requests from this network. Try again in an hour.");
            }

            release = PickRelease(json, emulator) ?? throw new UserException(
                $"No download for {emulator.name} was found at https://github.com/{emulator.repo}/releases");
            this.cache[emulator.repo] = release;
        }

        return release;
    }

    /// <summary>The newest release that has the wanted asset. GitHub lists releases newest first.</summary>
    public static EmulatorRelease PickRelease(string json, Emulator emulator)
    {
        JArray releases;

        try
        {
            // Dates stay as text: left alone, the parser would reformat them for this locale.
            releases = JsonConvert.DeserializeObject<JArray>(json,
                new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
        }
        catch (Exception e) when (e is JsonException or InvalidCastException)
        {
            throw new UserException($"GitHub sent an unexpected answer for {emulator.repo}.");
        }

        if (releases == null)
        {
            return null;
        }

        Regex pattern = new Regex(emulator.asset, RegexOptions.IgnoreCase);

        foreach (JToken release in releases)
        {
            if (release.Value<bool?>("draft") == true ||
                (release.Value<bool?>("prerelease") == true && !emulator.prerelease))
            {
                continue;
            }

            JToken asset = (release["assets"] as JArray)?
                .FirstOrDefault(a => pattern.IsMatch(a.Value<string>("name") ?? string.Empty));

            if (asset != null)
            {
                return new EmulatorRelease
                {
                    Tag = release.Value<string>("tag_name"),
                    Published = (release.Value<string>("published_at") ?? string.Empty).Split('T')[0],
                    AssetName = asset.Value<string>("name"),
                    Url = asset.Value<string>("browser_download_url")
                };
            }
        }

        return null;
    }

    public EmulatorStatus GetStatus(Device device, Emulator emulator)
    {
        EmulatorRelease latest = this.GetLatest(emulator);
        InstalledInfo info = this.settings.GetEmulator(device.id, emulator.id);
        EmulatorStatus status = new() { Emulator = emulator, Latest = latest };
        List<string> targets = Targets(device, emulator);

        if (info != null && info.version == latest.Tag && targets.All(this.installer.ExistsOnCard))
        {
            status.State = UpdateState.UpToDate;

            return status;
        }

        if (!targets.Any(this.installer.ExistsOnCard))
        {
            status.State = UpdateState.NotInstalled;

            return status;
        }

        // Files are there but not recorded as this release: compare them with it.
        byte[] data = this.ReadEmulator(emulator, latest);

        if (targets.All(target => this.installer.MatchesCard(target, data)))
        {
            this.settings.SetEmulator(device.id, emulator.id, latest.Tag, latest.AssetName);
            status.State = UpdateState.UpToDate;
        }
        else
        {
            status.State = UpdateState.UpdateAvailable;
            status.InstalledTag = info?.version;
        }

        return status;
    }

    public InstallResult Install(Device device, Emulator emulator)
    {
        EmulatorRelease latest = this.GetLatest(emulator);
        byte[] data = this.ReadEmulator(emulator, latest);

        InstallResult result = this.installer.InstallEntries(
            $"{device.id}-{emulator.id}", Targets(device, emulator).Select(target => (target, data)));

        this.settings.SetEmulator(device.id, emulator.id, latest.Tag, latest.AssetName);

        return result;
    }

    private byte[] ReadEmulator(Emulator emulator, EmulatorRelease release)
    {
        if (!Uri.TryCreate(release.Url, UriKind.Absolute, out Uri uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new UserException($"The download link for {emulator.name} is not an https address: {release.Url}");
        }

        string zip = this.installer.Download(release.Url, release.AssetName);

        return InstallService.ReadFileFromZip(zip, emulator.file) ?? throw new UserException(
            $"{release.AssetName} does not contain {emulator.file}. The emulator's packaging may have changed.");
    }

    private static List<string> Targets(Device device, Emulator emulator)
    {
        return emulator.install.Select(name => device.emulator_folder.Trim('/', '\\') + "/" + name).ToList();
    }
}
