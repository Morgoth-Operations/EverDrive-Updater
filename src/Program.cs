using System.Reflection;
using CommandLine;
using EverDriveUpdater.Models;
using EverDriveUpdater.Options;

namespace EverDriveUpdater;

internal static partial class Program
{
    internal static readonly string VERSION =
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";

    private static bool AssumeYes;

    private static int Main(string[] args)
    {
        try
        {
            ParserResult<object> result = Parser.Default.ParseArguments<
                MenuOptions, UpdateOptions, StatusOptions, ChangelogOptions, ReleasesOptions, EmulatorsOptions,
                DevicesOptions>(args);

            if (result.Value is BaseOptions baseOptions)
            {
                AssumeYes = baseOptions.AssumeYes;
            }

            return result.MapResult(
                (MenuOptions options) => RunMenu(options),
                (UpdateOptions options) => RunUpdate(options),
                (StatusOptions options) => RunStatus(options),
                (ChangelogOptions options) => RunChangelog(options),
                (ReleasesOptions options) => RunReleases(options),
                (EmulatorsOptions options) => RunEmulators(options),
                (DevicesOptions _) => RunDevices(),
                errors => errors.All(e => e.Tag is ErrorType.HelpRequestedError
                    or ErrorType.HelpVerbRequestedError or ErrorType.VersionRequestedError) ? 0 : 1);
        }
        catch (UserException e)
        {
            Console.Error.WriteLine("Error: " + e.Message);

            return 1;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Error: " + e.Message);
            Console.Error.WriteLine("Check that the SD card is still inserted and is not write-protected.");

            return 1;
        }
    }
}
