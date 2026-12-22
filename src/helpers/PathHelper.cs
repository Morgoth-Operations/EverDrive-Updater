using System.Text.RegularExpressions;

namespace EverDriveUpdater.Helpers;

public static class PathHelper
{
    /// <summary>
    /// Joins a relative path onto a root, reusing the casing of anything that already exists.
    /// SD cards are FAT and ignore case, but Linux can mount them case-sensitively, and the
    /// packages do not agree on casing ("EDN8/maps" and "EDN8/MAPS").
    /// </summary>
    public static string Resolve(string root, string relative)
    {
        string current = root;

        foreach (string segment in Split(relative))
        {
            string next = Path.Combine(current, segment);

            // Always look the name up, so the result has the on-disk casing on any file system.
            if (Directory.Exists(current))
            {
                string match = Directory.EnumerateFileSystemEntries(current)
                    .FirstOrDefault(e => string.Equals(Path.GetFileName(e), segment, StringComparison.OrdinalIgnoreCase));

                if (match != null)
                {
                    next = match;
                }
            }

            current = next;
        }

        return current;
    }

    public static bool Exists(string root, string relative)
    {
        string path = Resolve(root, relative);

        return Directory.Exists(path) || File.Exists(path);
    }

    public static string[] Split(string relative)
    {
        return (relative ?? string.Empty).Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>True when the path stays inside the root: no rooted paths and no ".." segments.</summary>
    public static bool IsSafeRelative(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.Contains(':'))
        {
            return false;
        }

        return Split(relative).All(segment => segment != ".." && segment != ".");
    }

    /// <summary>Glob match on forward-slash paths, ignoring case. "*" stays in one folder, "**" crosses folders.</summary>
    public static bool GlobMatch(string pattern, string relative)
    {
        string normalized = string.Join('/', Split(relative));
        string regex = Regex.Escape(string.Join('/', Split(pattern)))
            .Replace(@"\*\*", ".*")
            .Replace(@"\*", "[^/]*")
            .Replace(@"\?", "[^/]");

        return Regex.IsMatch(normalized, "^" + regex + "$", RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// On a FAT card macOS stores a file's extended attributes in a hidden "._name" file beside
    /// it. The cart would list that as a second, broken file, so it is removed.
    /// </summary>
    public static void RemoveAppleDouble(string file)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        string sidecar = Path.Combine(Path.GetDirectoryName(file)!, "._" + Path.GetFileName(file));

        try
        {
            File.Delete(sidecar);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Cosmetic only.
        }
    }
}
