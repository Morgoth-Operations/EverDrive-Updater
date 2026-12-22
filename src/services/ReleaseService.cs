using System.Net;
using System.Text.RegularExpressions;
using EverDriveUpdater.Helpers;
using EverDriveUpdater.Models;

namespace EverDriveUpdater.Services;

/// <summary>Reads the firmware server's directory listings to find what is available for a cart.</summary>
public class ReleaseService
{
    private static readonly Regex LISTING_ROW = new(
        @"<a href=""(?<href>[^""?][^""]*)"">[^<]*</a>\s+(?<date>\d{4}-\d{2}-\d{2} \d{2}:\d{2})\s+(?<size>\S+)",
        RegexOptions.Compiled);

    private readonly string baseUrl;
    private readonly Dictionary<string, List<Release>> cache = new();

    public ReleaseService(string baseUrl)
    {
        this.baseUrl = baseUrl.TrimEnd('/') + "/";
    }

    /// <summary>Every release for the cart, newest version first.</summary>
    public List<Release> GetReleases(Device device)
    {
        if (!this.cache.TryGetValue(device.id, out List<Release> releases))
        {
            string directory = this.baseUrl + device.url;

            releases = ParseListing(HttpHelper.Instance.GetString(directory), device, directory);
            this.cache[device.id] = releases;
        }

        if (releases.Count == 0)
        {
            throw new UserException(
                $"No firmware for {device.name} was found at {this.baseUrl + device.url}. The server layout may have changed.");
        }

        return releases;
    }

    public Release GetLatest(Device device) => this.GetReleases(device)[0];

    public Release Find(Device device, string version)
    {
        List<Release> releases = this.GetReleases(device);

        return releases.FirstOrDefault(r => VersionUtil.Same(r.Version, version)) ?? throw new UserException(
            $"{device.name} has no version '{version}'. Available: {string.Join(", ", releases.Select(r => r.Version))}");
    }

    public string GetChangelog(Device device)
    {
        if (string.IsNullOrEmpty(device.changelog))
        {
            throw new UserException($"Krikzz does not publish a changelog for {device.name}.");
        }

        return HttpHelper.Instance.GetString(this.baseUrl + device.url + device.changelog).Replace("\r", string.Empty);
    }

    public static List<Release> ParseListing(string html, Device device, string directoryUrl)
    {
        Regex pattern = new Regex(device.pattern, RegexOptions.IgnoreCase);
        List<Release> releases = new();

        foreach (Match row in LISTING_ROW.Matches(html))
        {
            string href = row.Groups["href"].Value;

            // Only files that sit in this directory: no sub-folders, no links elsewhere.
            if (href.Contains('/'))
            {
                continue;
            }

            string fileName = WebUtility.UrlDecode(href);
            Match match = pattern.Match(fileName);

            if (!match.Success)
            {
                continue;
            }

            releases.Add(new Release
            {
                Version = match.Groups[1].Value,
                FileName = fileName,
                Url = directoryUrl + href,
                Modified = row.Groups["date"].Value,
                Size = row.Groups["size"].Value
            });
        }

        releases.Sort((a, b) => VersionUtil.Compare(b.Version, a.Version));

        return releases;
    }
}
