using EverDriveUpdater.Helpers;
using EverDriveUpdater.Models;

namespace EverDriveUpdater.Services;

/// <summary>Works out which cart an SD card belongs to from the system folders on it.</summary>
public class DetectionService
{
    private readonly CatalogService catalog;

    public DetectionService(CatalogService catalog)
    {
        this.catalog = catalog;
    }

    /// <summary>
    /// The carts this SD card could belong to. Some carts share a folder (Mega EverDrive Pro and
    /// Core both use MEGA/), so the one with the most matching markers wins, and a tie returns
    /// every candidate for the user to choose from.
    /// </summary>
    public List<Device> Detect(string root)
    {
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
        {
            return new List<Device>();
        }

        List<Device> matches = this.catalog.Devices
            .Where(d => d.detect.Count > 0 && d.detect.All(marker => PathHelper.Exists(root, marker)))
            .ToList();

        if (matches.Count == 0)
        {
            return matches;
        }

        int best = matches.Max(d => d.detect.Count);

        return matches.Where(d => d.detect.Count == best).ToList();
    }

    /// <summary>Mounted drives that look like an EverDrive SD card.</summary>
    public List<string> ScanDrives()
    {
        List<string> found = new();

        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || drive.DriveType is DriveType.CDRom or DriveType.Network or DriveType.Ram)
                {
                    continue;
                }

                string root = drive.RootDirectory.FullName;

                if (root == "/" || root.StartsWith("/System", StringComparison.Ordinal) ||
                    root.StartsWith("/private", StringComparison.Ordinal))
                {
                    continue;
                }

                if (this.Detect(root).Count > 0)
                {
                    found.Add(root);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A drive that cannot be read is not one we can update.
            }
        }

        return found;
    }
}
