using System.IO.Compression;
using EverDriveUpdater.Models;
using EverDriveUpdater.Services;

namespace EverDriveUpdater.Tests;

public class InstallServiceTests
{
    [Fact]
    public void A_zip_install_adds_updates_and_leaves_everything_else_alone()
    {
        using TempCard card = new();
        card.Write("EDFC/OS.BIN", "old os");
        card.Write("EDFC/MAPS/000.RBF", "core 0");
        card.Write("EDFC/SAVE/zelda.sav", "my save");
        card.Write("roms/game.nes", "rom");

        string zip = card.MakeZip("nesos-v1.26.zip",
            ("EDFC/", null), ("EDFC/OS.BIN", "new os"), ("EDFC/MAPS/000.RBF", "core 0"),
            ("EDFC/MAPS/001.RBF", "core 1"), ("EDFC/SAVE/", null));

        SettingsService settings = new(card.Root);
        using InstallService installer = new(settings, card.Root);

        InstallResult result = installer.InstallZipPackage(Sample.ZipDevice, zip, Sample.Release("1.26", "nesos-v1.26.zip"));

        Assert.Equal((1, 1, 1), (result.Added, result.Updated, result.Unchanged));
        Assert.Equal("new os", card.Read("EDFC/OS.BIN"));
        Assert.Equal("core 1", card.Read("EDFC/MAPS/001.RBF"));
        Assert.Equal("my save", card.Read("EDFC/SAVE/zelda.sav"));
        Assert.Equal("rom", card.Read("roms/game.nes"));
        Assert.Equal("1.26", settings.GetInstalled("n8").version);

        // Only the replaced file is backed up, with its old content.
        using ZipArchive backup = ZipFile.OpenRead(result.BackupFile);
        ZipArchiveEntry entry = Assert.Single(backup.Entries);
        Assert.Equal("EDFC/OS.BIN", entry.FullName);
        Assert.Equal("old os", new StreamReader(entry.Open()).ReadToEnd());
    }

    [Fact]
    public void A_zip_install_makes_no_backup_when_backups_are_off_or_nothing_is_replaced()
    {
        using TempCard card = new();
        card.Write("EDFC/OS.BIN", "old os");

        string zip = card.MakeZip("nesos-v1.26.zip", ("EDFC/OS.BIN", "new os"));
        SettingsService settings = new(card.Root);
        settings.Config.backup_before_update = false;

        using InstallService installer = new(settings, card.Root);
        Release release = Sample.Release("1.26", "nesos-v1.26.zip");

        Assert.Null(installer.InstallZipPackage(Sample.ZipDevice, zip, release).BackupFile);

        settings.Config.backup_before_update = true;
        InstallResult second = installer.InstallZipPackage(Sample.ZipDevice, zip, release);

        Assert.Equal(1, second.Unchanged);
        Assert.Null(second.BackupFile);
        Assert.False(Directory.Exists(Path.Combine(card.Root, InstallService.BACKUP_FOLDER)));
    }

    [Fact]
    public void Preserved_files_are_not_overwritten_but_missing_ones_are_still_added()
    {
        using TempCard card = new();
        card.Write("ED64/save_db.txt", "my edits");

        string zip = card.MakeZip("OS-V3.11.zip",
            ("ED64/save_db.txt", "stock"), ("ED64/OS64.v64", "os"), ("ED64/bgr/bgr1.jpg", "picture"));

        SettingsService settings = new(card.Root);
        settings.Config.preserve.AddRange(new[] { "ED64/save_db.txt", "ED64/bgr/*" });

        using InstallService installer = new(settings, card.Root);
        InstallResult result = installer.InstallZipPackage(Sample.ZipDevice, zip, Sample.Release("3.11", "OS-V3.11.zip"));

        Assert.Equal("my edits", card.Read("ED64/save_db.txt"));
        Assert.Equal("picture", card.Read("ED64/bgr/bgr1.jpg"));
        Assert.Equal(new[] { "ED64/save_db.txt" }, result.Preserved);
        Assert.True(InstallService.ComparePackage(zip, card.Root, settings.Config.preserve).Matches);
    }

    [Fact]
    public void A_package_that_tries_to_leave_the_card_is_refused_before_anything_is_written()
    {
        using TempCard card = new();
        string zip = card.MakeZip("evil.zip", ("EDFC/OS.BIN", "os"), ("../escaped.txt", "bad"));

        using InstallService installer = new(new SettingsService(card.Root), card.Root);

        Assert.Throws<UserException>(() =>
            installer.InstallZipPackage(Sample.ZipDevice, zip, Sample.Release("1", "evil.zip")));
        Assert.False(card.Has("EDFC/OS.BIN"));
        Assert.False(File.Exists(Path.Combine(card.Root, "..", "escaped.txt")));
    }

    [Fact]
    public void ComparePackage_tells_matching_older_and_absent_installs_apart()
    {
        using TempCard card = new();
        string zip = card.MakeZip("nesos-v1.26.zip",
            ("EDFC/", null), ("EDFC/OS.BIN", "new os"), ("EDFC/MAPS/000.RBF", "core 0"), ("__MACOSX/EDFC/._OS.BIN", "junk"));

        PackageComparison absent = InstallService.ComparePackage(zip, card.Root, null);
        Assert.True(absent.NothingInstalled);
        Assert.False(absent.Matches);

        card.Write("EDFC/OS.BIN", "old os");
        card.Write("EDFC/MAPS/000.RBF", "core 0");
        PackageComparison older = InstallService.ComparePackage(zip, card.Root, null);
        Assert.Equal((1, 1, 0), (older.Same, older.Different, older.Missing));
        Assert.False(older.Matches);

        card.Write("EDFC/OS.BIN", "new os");
        Assert.True(InstallService.ComparePackage(zip, card.Root, null).Matches);
    }

    [Fact]
    public void A_damaged_zip_is_reported_as_a_user_error()
    {
        using TempCard card = new();
        string notZip = card.Write("broken.zip", "this is not a zip");

        Assert.Throws<UserException>(() => InstallService.ComparePackage(notZip, card.Root, null));
    }

    [Fact]
    public void Staging_an_efu_copies_it_and_removes_only_the_file_it_staged_before()
    {
        using TempCard card = new();
        string v1 = card.Write("../" + Path.GetFileName(card.Root) + "-packages/mega-pro-fw-v26.1202.efu", "firmware 1");
        string v2 = card.Write("../" + Path.GetFileName(card.Root) + "-packages/mega-pro-fw-v26.1206.efu", "firmware 2");
        card.Write("mega-pro-fw-v24.1129.efu", "copied by hand");

        SettingsService settings = new(card.Root);
        using InstallService installer = new(settings, card.Root);
        Device device = Sample.EfuDevice;

        InstallResult first = installer.StageEfu(device, v1, Sample.Release("26.1202", "mega-pro-fw-v26.1202.efu"));
        Assert.Empty(first.Removed);
        Assert.Equal("firmware 1", card.Read("mega-pro-fw-v26.1202.efu"));

        InstallResult second = installer.StageEfu(device, v2, Sample.Release("26.1206", "mega-pro-fw-v26.1206.efu"));
        Assert.Equal(new[] { "mega-pro-fw-v26.1202.efu" }, second.Removed);
        Assert.False(card.Has("mega-pro-fw-v26.1202.efu"));
        Assert.True(card.Has("mega-pro-fw-v24.1129.efu"));
        Assert.Equal("firmware 2", card.Read("mega-pro-fw-v26.1206.efu"));
        Assert.Equal("26.1206", settings.GetInstalled("mega-pro").version);
    }

    [Fact]
    public void Efu_files_go_to_the_configured_folder_and_old_ones_stay_when_cleanup_is_off()
    {
        using TempCard card = new();
        string v1 = card.Write("../" + Path.GetFileName(card.Root) + "-packages/mega-pro-fw-v26.1202.efu", "firmware 1");
        string v2 = card.Write("../" + Path.GetFileName(card.Root) + "-packages/mega-pro-fw-v26.1206.efu", "firmware 2");

        SettingsService settings = new(card.Root);
        settings.Config.efu_folder = "firmware";
        settings.Config.delete_old_firmware_files = false;

        using InstallService installer = new(settings, card.Root);
        installer.StageEfu(Sample.EfuDevice, v1, Sample.Release("26.1202", "mega-pro-fw-v26.1202.efu"));
        installer.StageEfu(Sample.EfuDevice, v2, Sample.Release("26.1206", "mega-pro-fw-v26.1206.efu"));

        Assert.True(card.Has("firmware/mega-pro-fw-v26.1202.efu"));
        Assert.True(card.Has("firmware/mega-pro-fw-v26.1206.efu"));

        settings.Config.efu_folder = "../elsewhere";
        Assert.Throws<UserException>(() =>
            installer.StageEfu(Sample.EfuDevice, v2, Sample.Release("26.1206", "mega-pro-fw-v26.1206.efu")));
    }

    [Fact]
    public void Status_is_read_from_the_record_or_the_staged_file_without_a_download()
    {
        using TempCard card = new();
        SettingsService settings = new(card.Root);
        using InstallService installer = new(settings, card.Root);

        Release efu = Sample.Release("26.1206", "mega-pro-fw-v26.1206.efu");
        Assert.Equal(UpdateState.UpdateAvailable, installer.GetStatus(Sample.EfuDevice, efu).State);

        card.Write("mega-pro-fw-v26.1206.efu", "firmware");
        Assert.Equal(UpdateState.Staged, installer.GetStatus(Sample.EfuDevice, efu).State);

        File.Delete(Path.Combine(card.Root, "mega-pro-fw-v26.1206.efu"));
        Assert.Equal(UpdateState.UpToDate, installer.GetStatus(Sample.EfuDevice, efu).State);

        card.Write("EDFC/OS.BIN", "os");
        settings.SetInstalled("n8", "1.26", "nesos-v1.26.zip");
        StatusResult zip = installer.GetStatus(Sample.ZipDevice, Sample.Release("1.26", "nesos-v1.26.zip"));
        Assert.Equal(UpdateState.UpToDate, zip.State);
        Assert.Equal("1.26", zip.InstalledVersion);
    }

    [Fact]
    public void Settings_survive_a_reload_and_a_broken_file_is_reported()
    {
        using TempCard card = new();
        SettingsService settings = new(card.Root);

        Assert.False(SettingsService.ExistsIn(card.Root));

        settings.Config.device = "n8-pro";
        settings.SetInstalled("n8-pro", "25.1123", "edn8-pro-fw-v25.1123.efu");

        SettingsService reloaded = new(card.Root);
        Assert.Equal("n8-pro", reloaded.Config.device);
        Assert.Equal("25.1123", reloaded.GetInstalled("n8-pro").version);
        Assert.Null(reloaded.GetInstalled("n8"));

        card.Write(SettingsService.FILENAME, "{ broken");
        Assert.Throws<UserException>(() => new SettingsService(card.Root));
    }
}
