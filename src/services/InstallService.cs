using System.IO.Compression;
using EverDriveUpdater.Helpers;
using EverDriveUpdater.Models;

namespace EverDriveUpdater.Services;

/// <summary>
/// Puts firmware on the SD card. ZIP packages hold the cart's system folder (OS plus FPGA cores
/// and mappers) and are copied over the one on the card. EFU packages are a single file that
/// the cart installs from its own menu, so they are only copied to the card.
/// </summary>
public class InstallService : IDisposable
{
    public const string BACKUP_FOLDER = "edupdate_backups";

    private static readonly string[] JUNK = { "__MACOSX/", ".DS_Store", "Thumbs.db" };

    private readonly SettingsService settings;
    private readonly string root;
    private readonly string tempDirectory;
    private readonly Dictionary<string, string> downloads = new();

    public Action<string> Log { get; set; } = _ => { };

    public InstallService(SettingsService settings, string root)
    {
        this.settings = settings;
        this.root = Path.GetFullPath(root);
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "edupdate-" + Environment.ProcessId);
    }

    public StatusResult GetStatus(Device device, Release latest)
    {
        return device.IsEfu ? this.GetEfuStatus(device, latest) : this.GetZipStatus(device, latest);
    }

    public InstallResult Install(Device device, Release release)
    {
        string package = this.Download(release);

        return device.IsEfu
            ? this.StageEfu(device, package, release)
            : this.InstallZipPackage(device, package, release);
    }

    private StatusResult GetZipStatus(Device device, Release latest)
    {
        InstalledInfo info = this.settings.GetInstalled(device.id);
        StatusResult status = new() { Device = device, Latest = latest };

        if (info != null && VersionUtil.Same(info.version, latest.Version) &&
            PathHelper.Exists(this.root, device.system_folder))
        {
            status.State = UpdateState.UpToDate;
            status.InstalledVersion = latest.Version;
            status.Detail = $"installed on {info.date}";

            return status;
        }

        // No record of the newest version, so compare the files themselves.
        this.Log($"Comparing the SD card with {device.name} v{latest.Version}...");

        PackageComparison comparison = ComparePackage(this.Download(latest), this.root, this.settings.Config.preserve);

        if (comparison.Matches)
        {
            this.settings.SetInstalled(device.id, latest.Version, latest.FileName);
            status.State = UpdateState.UpToDate;
            status.InstalledVersion = latest.Version;
            status.Detail = "the files on the SD card match";
        }
        else if (comparison.NothingInstalled)
        {
            status.State = UpdateState.NotInstalled;
            status.Detail = $"no {device.system_folder} system files on the SD card";
        }
        else
        {
            status.State = UpdateState.UpdateAvailable;
            status.InstalledVersion = info?.version;
            status.Detail = $"{comparison.Different} file(s) differ, {comparison.Missing} missing";
        }

        return status;
    }

    private StatusResult GetEfuStatus(Device device, Release latest)
    {
        InstalledInfo info = this.settings.GetInstalled(device.id);
        StatusResult status = new() { Device = device, Latest = latest, InstalledVersion = info?.version };

        if (File.Exists(this.EfuPath(latest.FileName)))
        {
            if (info == null || !VersionUtil.Same(info.version, latest.Version))
            {
                this.settings.SetInstalled(device.id, latest.Version, latest.FileName);
            }

            status.State = UpdateState.Staged;
            status.InstalledVersion = latest.Version;
            status.Detail = $"{latest.FileName} is on the SD card";
        }
        else if (info != null && VersionUtil.Same(info.version, latest.Version))
        {
            status.State = UpdateState.UpToDate;
            status.Detail = $"copied to the SD card on {info.date}";
        }
        else
        {
            status.State = UpdateState.UpdateAvailable;
        }

        return status;
    }

    /// <summary>Copies a ZIP package's files onto the SD card. Nothing on the card is deleted.</summary>
    public InstallResult InstallZipPackage(Device device, string zipPath, Release release)
    {
        InstallResult result = this.InstallEntries(device.id, ReadPackage(zipPath));

        this.settings.SetInstalled(device.id, release.Version, release.FileName);

        return result;
    }

    /// <summary>
    /// Writes files to the SD card: identical ones are skipped, preserved ones are left alone,
    /// and replaced ones are backed up first. Data is null for a folder.
    /// </summary>
    public InstallResult InstallEntries(string backupLabel, IEnumerable<(string Name, byte[] Data)> entries)
    {
        InstallResult result = new();
        List<string> directories = new();
        List<(string Name, string Destination, byte[] Data)> writes = new();
        List<(string Name, string Destination)> replaced = new();

        foreach ((string name, byte[] data) in entries)
        {
            string destination = this.Destination(name);

            if (data == null)
            {
                directories.Add(destination);
            }
            else if (!File.Exists(destination))
            {
                result.Added++;
                writes.Add((name, destination, data));
            }
            else if (this.settings.Config.preserve.Any(pattern => PathHelper.GlobMatch(pattern, name)))
            {
                result.Preserved.Add(name);
            }
            else if (SameContent(destination, data))
            {
                result.Unchanged++;
            }
            else
            {
                result.Updated++;
                replaced.Add((name, destination));
                writes.Add((name, destination, data));
            }
        }

        if (this.settings.Config.backup_before_update && replaced.Count > 0)
        {
            result.BackupFile = this.Backup(backupLabel, replaced);
        }

        foreach (string directory in directories)
        {
            Directory.CreateDirectory(directory);
        }

        foreach ((string _, string destination, byte[] data) in writes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.WriteAllBytes(destination, data);
            PathHelper.RemoveAppleDouble(destination);
        }

        return result;
    }

    /// <summary>The bytes of one file in a ZIP, found by file name in any folder. Null when absent.</summary>
    public static byte[] ReadFileFromZip(string zipPath, string fileName)
    {
        foreach ((string name, byte[] data) in ReadPackage(zipPath))
        {
            if (data != null && string.Equals(Path.GetFileName(name), fileName, StringComparison.OrdinalIgnoreCase))
            {
                return data;
            }
        }

        return null;
    }

    public bool MatchesCard(string relative, byte[] data)
    {
        string destination = this.Destination(relative);

        return File.Exists(destination) && SameContent(destination, data);
    }

    public bool ExistsOnCard(string relative) => File.Exists(this.Destination(relative));

    /// <summary>Copies an EFU file to the SD card and removes the older one this tool put there.</summary>
    public InstallResult StageEfu(Device device, string localFile, Release release)
    {
        InstallResult result = new();
        InstalledInfo previous = this.settings.GetInstalled(device.id);
        string destination = this.EfuPath(release.FileName);

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(localFile, destination + ".part", true);
        File.Move(destination + ".part", destination, true);
        PathHelper.RemoveAppleDouble(destination);
        result.StagedFile = destination;

        if (this.settings.Config.delete_old_firmware_files && !string.IsNullOrEmpty(previous?.file))
        {
            // Only the file recorded in the settings is removed, never one the user copied over.
            string oldName = Path.GetFileName(previous.file);
            string oldFile = this.EfuPath(oldName);

            if (!string.Equals(oldName, release.FileName, StringComparison.OrdinalIgnoreCase) &&
                oldName.EndsWith(".efu", StringComparison.OrdinalIgnoreCase) && File.Exists(oldFile))
            {
                File.Delete(oldFile);
                result.Removed.Add(oldName);
            }
        }

        this.settings.SetInstalled(device.id, release.Version, release.FileName);

        return result;
    }

    public static PackageComparison ComparePackage(string zipPath, string root, IEnumerable<string> preserve)
    {
        PackageComparison comparison = new();
        List<string> patterns = (preserve ?? Enumerable.Empty<string>()).ToList();

        foreach ((string name, byte[] data) in ReadPackage(zipPath))
        {
            if (data == null)
            {
                continue;
            }

            string destination = PathHelper.Resolve(root, name);

            if (!File.Exists(destination))
            {
                comparison.Missing++;
            }
            else if (patterns.Any(pattern => PathHelper.GlobMatch(pattern, name)) || SameContent(destination, data))
            {
                comparison.Same++;
            }
            else
            {
                comparison.Different++;
            }
        }

        return comparison;
    }

    /// <summary>The package's entries with forward-slash names. Data is null for a folder.</summary>
    private static IEnumerable<(string Name, byte[] Data)> ReadPackage(string zipPath)
    {
        using ZipArchive archive = OpenArchive(zipPath);

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string name = entry.FullName.Replace('\\', '/');

            if (JUNK.Any(junk => name.StartsWith(junk, StringComparison.OrdinalIgnoreCase) ||
                                 name.EndsWith("/" + junk, StringComparison.OrdinalIgnoreCase) || name == junk))
            {
                continue;
            }

            if (!PathHelper.IsSafeRelative(name))
            {
                throw new UserException($"The package contains an unsafe path and was not installed: {name}");
            }

            if (name.EndsWith('/'))
            {
                yield return (name.TrimEnd('/'), null);
                continue;
            }

            using Stream stream = entry.Open();
            using MemoryStream buffer = new();

            stream.CopyTo(buffer);

            yield return (name, buffer.ToArray());
        }
    }

    private static ZipArchive OpenArchive(string zipPath)
    {
        try
        {
            return ZipFile.OpenRead(zipPath);
        }
        catch (InvalidDataException)
        {
            throw new UserException($"{Path.GetFileName(zipPath)} is not a valid ZIP file. The download may be damaged.");
        }
    }

    private static bool SameContent(string file, byte[] data)
    {
        return new FileInfo(file).Length == data.Length && File.ReadAllBytes(file).AsSpan().SequenceEqual(data);
    }

    private string Backup(string label, List<(string Name, string Destination)> files)
    {
        string folder = Path.Combine(this.root, BACKUP_FOLDER);
        string backupFile = Path.Combine(folder, $"{label}_{DateTime.Now:yyyyMMdd-HHmmss}.zip");

        Directory.CreateDirectory(folder);

        using ZipArchive archive = ZipFile.Open(backupFile, ZipArchiveMode.Create);

        foreach ((string name, string destination) in files)
        {
            archive.CreateEntryFromFile(destination, name);
        }

        return backupFile;
    }

    private string Destination(string relative)
    {
        string destination = Path.GetFullPath(PathHelper.Resolve(this.root, relative));
        string prefix = this.root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        if (!destination.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new UserException($"Refusing to write outside the SD card: {relative}");
        }

        return destination;
    }

    private string EfuPath(string fileName)
    {
        string folder = this.settings.Config.efu_folder ?? string.Empty;

        if (folder.Trim('/', '\\').Length == 0)
        {
            return this.Destination(fileName);
        }

        if (!PathHelper.IsSafeRelative(folder))
        {
            throw new UserException($"The efu_folder setting must be a folder on the SD card, not '{folder}'.");
        }

        return this.Destination(folder.Trim('/', '\\') + "/" + fileName);
    }

    private string Download(Release release) => this.Download(release.Url, release.FileName);

    /// <summary>Downloads to a temp folder, once per run. Returns the local file.</summary>
    public string Download(string url, string fileName)
    {
        if (this.downloads.TryGetValue(url, out string cached) && File.Exists(cached))
        {
            return cached;
        }

        Directory.CreateDirectory(this.tempDirectory);

        string file = Path.Combine(this.tempDirectory, Path.GetFileName(fileName));

        this.Log($"Downloading {fileName}...");
        HttpHelper.Instance.DownloadFile(url, file);
        this.downloads[url] = file;

        return file;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(this.tempDirectory))
            {
                Directory.Delete(this.tempDirectory, true);
            }
        }
        catch (IOException)
        {
            // Leftover temp files are harmless.
        }
    }
}
