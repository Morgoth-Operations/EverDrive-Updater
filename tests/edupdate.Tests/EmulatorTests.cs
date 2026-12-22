using EverDriveUpdater.Models;
using EverDriveUpdater.Services;

namespace EverDriveUpdater.Tests;

public class EmulatorTests
{
    // Trimmed copy of what GitHub's releases API returns, newest first.
    private const string RELEASES = """
        [
          { "tag_name": "v3-draft", "draft": true, "prerelease": false, "published_at": null,
            "assets": [ { "name": "Emu.zip", "browser_download_url": "https://github.com/a/b/releases/download/v3-draft/Emu.zip" } ] },
          { "tag_name": "v2-beta", "draft": false, "prerelease": true, "published_at": "2026-05-02T10:00:00Z",
            "assets": [ { "name": "Emu.zip", "browser_download_url": "https://github.com/a/b/releases/download/v2-beta/Emu.zip" } ] },
          { "tag_name": "v1.5", "draft": false, "prerelease": false, "published_at": "2026-04-01T10:00:00Z",
            "assets": [ { "name": "source-notes.txt", "browser_download_url": "https://github.com/a/b/releases/download/v1.5/source-notes.txt" } ] },
          { "tag_name": "v1", "draft": false, "prerelease": false, "published_at": "2026-01-15T10:00:00Z",
            "assets": [ { "name": "Emu.zip", "browser_download_url": "https://github.com/a/b/releases/download/v1/Emu.zip" } ] }
        ]
        """;

    private static Emulator Emu(bool prerelease = false) => new()
    {
        id = "emu", name = "Emu", repo = "a/b", asset = @"^Emu.*\.zip$", file = "emu.gba",
        install = new List<string> { "gb.gba", "gbc.gba" }, prerelease = prerelease
    };

    [Fact]
    public void PickRelease_takes_the_newest_stable_release_that_has_the_asset()
    {
        EmulatorRelease release = EmulatorService.PickRelease(RELEASES, Emu());

        Assert.Equal("v1", release.Tag);
        Assert.Equal("2026-01-15", release.Published);
        Assert.Equal("Emu.zip", release.AssetName);
        Assert.Equal("https://github.com/a/b/releases/download/v1/Emu.zip", release.Url);
    }

    [Fact]
    public void PickRelease_accepts_a_prerelease_only_when_the_emulator_allows_it_and_never_a_draft()
    {
        Assert.Equal("v2-beta", EmulatorService.PickRelease(RELEASES, Emu(prerelease: true)).Tag);
    }

    [Fact]
    public void PickRelease_reports_nothing_found_and_rejects_an_unexpected_answer()
    {
        Emulator other = Emu();
        other.asset = @"^Other\.zip$";

        Assert.Null(EmulatorService.PickRelease(RELEASES, other));
        Assert.Null(EmulatorService.PickRelease("[]", Emu()));
        Assert.Throws<UserException>(() => EmulatorService.PickRelease("""{"message":"Not Found"}""", Emu()));
    }

    [Fact]
    public void The_built_in_emulators_are_valid_and_the_untested_ones_are_marked_experimental()
    {
        Device gba = new CatalogService().Get("gba");

        Assert.Equal("GBASYS/emu", gba.emulator_folder);
        Assert.Equal(new[] { "goomba", "pocketnes" }, gba.emulators.Where(e => !e.experimental).Select(e => e.id));
        Assert.Equal(new[] { "s8gba", "ngpgba" }, gba.emulators.Where(e => e.experimental).Select(e => e.id));
        Assert.Equal(new[] { "gb.gba", "gbc.gba" }, gba.emulators[0].install);
    }

    [Theory]
    [InlineData("\"repo\":\"not-a-repo\",\"asset\":\"x\",\"file\":\"e.gba\",\"install\":[\"gb.gba\"]")]
    [InlineData("\"repo\":\"a/b\",\"asset\":\"x\",\"file\":\"e.gba\",\"install\":[]")]
    [InlineData("\"repo\":\"a/b\",\"asset\":\"x\",\"file\":\"e.gba\",\"install\":[\"../gb.gba\"]")]
    [InlineData("\"repo\":\"a/b\",\"asset\":\"x\",\"file\":\"e.gba\",\"install\":[\"sub/gb.gba\"]")]
    [InlineData("\"repo\":\"a/b\",\"asset\":\"(\",\"file\":\"e.gba\",\"install\":[\"gb.gba\"]")]
    public void Parse_rejects_a_broken_emulator_entry(string fields)
    {
        string json = "[{\"id\":\"x\",\"type\":\"zip\",\"url\":\"x/\",\"pattern\":\"v(\\\\d+)\",\"system_folder\":\"S\"," +
                      "\"emulator_folder\":\"S/emu\",\"emulators\":[{\"id\":\"e\"," + fields + "}]}]";

        Assert.Throws<UserException>(() => CatalogService.Parse(json));
    }

    [Fact]
    public void Select_leaves_experimental_emulators_out_unless_asked_or_named()
    {
        using TempCard card = new();
        Device gba = new CatalogService().Get("gba");
        SettingsService settings = new(card.Root);
        using InstallService installer = new(settings, card.Root);
        EmulatorService emulators = new(settings, installer);

        Assert.Equal(new[] { "goomba", "pocketnes" }, emulators.Select(gba, false).Select(e => e.id));
        Assert.Equal(4, emulators.Select(gba, true).Count);
        Assert.Equal("s8gba", Assert.Single(emulators.Select(gba, false, "S8GBA")).id);
        Assert.Throws<UserException>(() => emulators.Select(gba, false, "nope"));

        settings.Config.experimental_emulators = true;
        Assert.Equal(4, emulators.Select(gba, false).Count);
    }

    [Fact]
    public void An_emulator_is_found_in_its_zip_and_installed_under_every_name()
    {
        using TempCard card = new();
        card.Write("GBASYS/emu/gb.gba", "old emulator");
        card.Write("GBASYS/emu/readme.txt", "notes");

        string zip = card.MakeZip("Emu.zip", ("tools/pack.exe", "tool"), ("bin/EMU.GBA", "new emulator"));
        byte[] data = InstallService.ReadFileFromZip(zip, "emu.gba");

        Assert.NotNull(data);
        Assert.Null(InstallService.ReadFileFromZip(zip, "missing.gba"));

        using InstallService installer = new(new SettingsService(card.Root), card.Root);

        Assert.False(installer.MatchesCard("GBASYS/emu/gb.gba", data));
        Assert.False(installer.ExistsOnCard("GBASYS/emu/gbc.gba"));

        InstallResult result = installer.InstallEntries("gba-emu",
            new[] { ("GBASYS/emu/gb.gba", data), ("GBASYS/emu/gbc.gba", data) });

        Assert.Equal((1, 1, 0), (result.Added, result.Updated, result.Unchanged));
        Assert.Equal("new emulator", card.Read("GBASYS/emu/gb.gba"));
        Assert.Equal("new emulator", card.Read("GBASYS/emu/gbc.gba"));
        Assert.Equal("notes", card.Read("GBASYS/emu/readme.txt"));
        Assert.True(installer.MatchesCard("GBASYS/emu/gbc.gba", data));
        Assert.Contains("gba-emu_", Path.GetFileName(result.BackupFile));
    }

    [Fact]
    public void Emulator_records_are_kept_apart_from_firmware_records()
    {
        using TempCard card = new();
        SettingsService settings = new(card.Root);

        settings.SetEmulator("gba", "goomba", "2019-5-4", "goombacolor_2019_5_4.zip");

        SettingsService reloaded = new(card.Root);
        Assert.Equal("2019-5-4", reloaded.GetEmulator("gba", "goomba").version);
        Assert.Null(reloaded.GetEmulator("gba", "pocketnes"));
        Assert.Null(reloaded.GetInstalled("gba"));
    }
}
