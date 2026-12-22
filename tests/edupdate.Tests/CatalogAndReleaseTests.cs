using EverDriveUpdater.Models;
using EverDriveUpdater.Services;

namespace EverDriveUpdater.Tests;

public class CatalogAndReleaseTests
{
    // The markup the firmware server produces for a directory listing.
    private const string LISTING = """
        <pre>      <a href="?C=N;O=D">Name</a>   <a href="?C=M;O=A">Last modified</a>   <a href="?C=S;O=A">Size</a><hr>
        <img src="/ico/back.png" alt="[PARENTDIR]"> <a href="/pub/support/turbo-everdrive/pro-series/">Parent Directory</a>          -
        <img src="/ico/folder.png" alt="[DIR]"> <a href="beta/">beta/</a>                   2024-12-17 14:00    -
        <img src="/ico/txt.png" alt="[   ]"> <a href="changelog.txt">changelog.txt</a>           2026-09-24 18:00  2.7K
        <img src="/ico/unknown.png" alt="[   ]"> <a href="edturbo-fw-v1.06.efu">edturbo-fw-v1.06.efu</a>    2024-03-11 00:50  499K
        <img src="/ico/unknown.png" alt="[   ]"> <a href="edturbo-pro-fw-v24.1217.efu">edturbo-pro-fw-v24.1217.efu</a> 2024-12-17 14:01  500K
        <img src="/ico/unknown.png" alt="[   ]"> <a href="edturbo-pro-fw-v26.0923.efu">edturbo-pro-fw-v26.0923.efu</a> 2026-09-23 09:38  500K
        <img src="/ico/zip.png" alt="[   ]"> <a href="recovery-fw.zip">recovery-fw.zip</a>         2025-01-07 13:35  294K
        <img src="/ico/zip.png" alt="[   ]"> <a href="gbatheme%20v1.0.0.0.zip">gbatheme v1.0.0.0.zip</a>   2025-11-04 00:38  150K
        </pre>
        """;

    [Fact]
    public void The_built_in_catalog_is_valid_and_has_unique_ids()
    {
        CatalogService catalog = new();

        Assert.Equal("built-in", catalog.Source);
        Assert.True(catalog.Devices.Count >= 16);
        Assert.Equal(catalog.Devices.Count, catalog.Devices.Select(d => d.id).Distinct().Count());
        Assert.All(catalog.Devices, d => Assert.NotEmpty(d.detect));
    }

    [Fact]
    public void A_devices_json_beside_the_settings_replaces_the_built_in_catalog()
    {
        using TempCard card = new();
        card.Write(CatalogService.FILENAME,
            """[{"id":"mine","name":"Mine","type":"zip","url":"x/","pattern":"^os-v(\\d+)\\.zip$","system_folder":"SYS"}]""");

        CatalogService catalog = new(card.Root);

        Assert.Equal("mine", Assert.Single(catalog.Devices).id);
        Assert.Throws<UserException>(() => catalog.Get("n8-pro"));
    }

    [Theory]
    [InlineData("""[{"id":"x","type":"zip","url":"x/","pattern":"no-group","system_folder":"S"}]""")]
    [InlineData("""[{"id":"x","type":"rar","url":"x/","pattern":"v(\\d+)","system_folder":"S"}]""")]
    [InlineData("""[{"id":"x","type":"zip","url":"x/","pattern":"v(\\d+)"}]""")]
    [InlineData("not json")]
    public void Parse_rejects_a_broken_catalog(string json)
    {
        Assert.Throws<UserException>(() => CatalogService.Parse(json));
    }

    [Fact]
    public void ParseListing_keeps_matching_files_newest_first()
    {
        Device device = new CatalogService().Get("turbo-pro");

        List<Release> releases = ReleaseService.ParseListing(LISTING, device, "https://host/dir/");

        Assert.Equal(new[] { "26.0923", "24.1217", "1.06" }, releases.Select(r => r.Version));
        Assert.Equal("edturbo-pro-fw-v26.0923.efu", releases[0].FileName);
        Assert.Equal("https://host/dir/edturbo-pro-fw-v26.0923.efu", releases[0].Url);
        Assert.Equal("2026-09-23 09:38", releases[0].Modified);
        Assert.Equal("500K", releases[0].Size);
    }

    [Fact]
    public void ParseListing_decodes_names_but_keeps_the_encoded_url()
    {
        Device device = Sample.ZipDevice;
        device.pattern = @"^gbatheme v(\d+(?:\.\d+)+)\.zip$";

        Release release = Assert.Single(ReleaseService.ParseListing(LISTING, device, "https://host/dir/"));

        Assert.Equal("gbatheme v1.0.0.0.zip", release.FileName);
        Assert.Equal("https://host/dir/gbatheme%20v1.0.0.0.zip", release.Url);
    }

    [Fact]
    public void Detect_prefers_the_cart_with_the_most_matching_markers()
    {
        using TempCard card = new();
        DetectionService detection = new(new CatalogService());

        Assert.Empty(detection.Detect(card.Root));

        card.Write("MEGA/syscore/bram-null.dat", "x");
        Assert.Equal("mega-core", Assert.Single(detection.Detect(card.Root)).id);

        card.Write("MEGA/edapp/nes/app.md", "x");
        Assert.Equal("mega-pro", Assert.Single(detection.Detect(card.Root)).id);
    }

    [Fact]
    public void Detect_returns_every_candidate_when_it_cannot_decide()
    {
        using TempCard card = new();
        card.Write("SPED/OS.SMC", "x");
        card.Write("SPED/SNESOS.SMC", "x");

        List<Device> detected = new DetectionService(new CatalogService()).Detect(card.Root);

        Assert.Equal(new[] { "snes-v2", "snes-x" }, detected.Select(d => d.id).OrderBy(id => id));
    }
}
