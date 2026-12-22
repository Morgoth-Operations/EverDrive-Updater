using System.IO.Compression;
using System.Text;
using EverDriveUpdater.Models;

namespace EverDriveUpdater.Tests;

/// <summary>A throwaway folder that stands in for an SD card.</summary>
public sealed class TempCard : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "edupdate-test-" + Guid.NewGuid().ToString("N"));

    public TempCard() => Directory.CreateDirectory(this.Root);

    public string Write(string relative, string content)
    {
        string path = Path.Combine(this.Root, relative);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);

        return path;
    }

    public string Read(string relative) => File.ReadAllText(Path.Combine(this.Root, relative));

    public bool Has(string relative) => File.Exists(Path.Combine(this.Root, relative));

    /// <summary>Builds a ZIP outside the card. A null value makes a folder entry.</summary>
    public string MakeZip(string name, params (string Path, string Content)[] entries)
    {
        string folder = Path.Combine(this.Root, "..", Path.GetFileName(this.Root) + "-packages");
        string zipPath = Path.Combine(folder, name);

        Directory.CreateDirectory(folder);
        File.Delete(zipPath);

        using ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);

        foreach ((string path, string content) in entries)
        {
            ZipArchiveEntry entry = archive.CreateEntry(path);

            if (content != null)
            {
                using Stream stream = entry.Open();
                stream.Write(Encoding.UTF8.GetBytes(content));
            }
        }

        return zipPath;
    }

    public void Dispose()
    {
        foreach (string folder in new[] { this.Root, this.Root + "-packages" })
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }
}

public static class Sample
{
    public static Device ZipDevice => new()
    {
        id = "n8", name = "EverDrive-N8", type = Device.TYPE_ZIP, url = "n8/", system_folder = "EDFC",
        pattern = @"^nesos-v(\d+(?:\.\d+)+)\.zip$", detect = new List<string> { "EDFC/OS.BIN" }
    };

    public static Device EfuDevice => new()
    {
        id = "mega-pro", name = "Mega EverDrive Pro", type = Device.TYPE_EFU, url = "mega/", system_folder = "MEGA",
        pattern = @"^mega-pro-fw-v(\d+(?:\.\d+)+)\.efu$", detect = new List<string> { "MEGA/syscore" }
    };

    public static Release Release(string version, string fileName) => new()
    {
        Version = version, FileName = fileName, Url = "https://example.invalid/" + fileName
    };
}
