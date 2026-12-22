using EverDriveUpdater.Helpers;

namespace EverDriveUpdater.Tests;

public class HelperTests
{
    [Theory]
    [InlineData("3.11", "3.9", 1)]
    [InlineData("3.09", "3.10", -1)]
    [InlineData("26.1207", "26.1014", 1)]
    [InlineData("24.1213", "1.06", 1)]
    [InlineData("v7", "7", 0)]
    [InlineData("1.0", "1", 0)]
    public void Compare_orders_dotted_versions_numerically(string a, string b, int expected)
    {
        Assert.Equal(expected, Math.Sign(VersionUtil.Compare(a, b)));
    }

    [Theory]
    [InlineData("EDFC/OS.BIN", true)]
    [InlineData("../outside.bin", false)]
    [InlineData("EDFC/../../outside.bin", false)]
    [InlineData("/etc/passwd", false)]
    [InlineData("C:/Windows/x", false)]
    [InlineData("", false)]
    public void IsSafeRelative_rejects_paths_that_leave_the_card(string path, bool expected)
    {
        Assert.Equal(expected, PathHelper.IsSafeRelative(path));
    }

    [Theory]
    [InlineData("ED64/save_db.txt", "ED64/save_db.txt", true)]
    [InlineData("ed64/SAVE_DB.TXT", "ED64/save_db.txt", true)]
    [InlineData("ED64/bgr/*", "ED64/bgr/bgr1.jpg", true)]
    [InlineData("ED64/*", "ED64/bgr/bgr1.jpg", false)]
    [InlineData("ED64/**", "ED64/bgr/bgr1.jpg", true)]
    [InlineData("*.jpg", "ED64/bgr/bgr1.jpg", false)]
    public void GlobMatch_follows_the_documented_rules(string pattern, string path, bool expected)
    {
        Assert.Equal(expected, PathHelper.GlobMatch(pattern, path));
    }

    [Fact]
    public void Resolve_reuses_the_casing_already_on_the_card()
    {
        using TempCard card = new();
        card.Write("EDN8/MAPS/000.RBF", "x");

        string resolved = PathHelper.Resolve(card.Root, "edn8/maps/001.RBF");

        Assert.Equal(Path.Combine(card.Root, "EDN8", "MAPS", "001.RBF"), resolved);
        Assert.True(PathHelper.Exists(card.Root, "edn8/maps/000.rbf"));
    }
}
