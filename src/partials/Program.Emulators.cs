using EverDriveUpdater.Models;
using EverDriveUpdater.Options;

namespace EverDriveUpdater;

internal static partial class Program
{
    private static int RunEmulators(EmulatorsOptions options)
    {
        using Context context = CreateContext(options);
        Device device = ResolveDevice(context, options);

        UpdateEmulators(context, device, options, false);

        return 0;
    }

    private static void UpdateEmulators(Context context, Device device, EmulatorsOptions options, bool confirm)
    {
        if (device.emulators.Count == 0)
        {
            throw new UserException($"edupdate has no emulators for {device.name}.");
        }

        List<Emulator> selected = context.Emulators.Select(device, options.Experimental, options.Emulator);
        List<(Emulator Emulator, EmulatorStatus Status)> pending = new();

        Console.WriteLine();
        Console.WriteLine($"Emulators for {device.name}, in {device.emulator_folder} on the SD card:");

        foreach (Emulator emulator in selected)
        {
            EmulatorStatus status = context.Emulators.GetStatus(device, emulator);
            string state = status.State switch
            {
                UpdateState.UpToDate => "up to date",
                UpdateState.NotInstalled => "not installed",
                _ => status.InstalledTag != null ? $"update available (installed: {status.InstalledTag})" : "update available"
            };
            string untested = emulator.experimental ? "  [not confirmed to work with this cart]" : string.Empty;

            Console.WriteLine($"  {emulator.name,-13} {emulator.systems,-27} {status.Latest.Tag,-11} {state}{untested}");

            if (status.State != UpdateState.UpToDate || options.Force)
            {
                pending.Add((emulator, status));
            }
        }

        int hidden = device.emulators.Count - selected.Count;

        if (hidden > 0 && string.IsNullOrWhiteSpace(options.Emulator))
        {
            Console.WriteLine($"  {hidden} more not confirmed to work with this cart. Include them with --experimental.");
        }

        if (options.Check || pending.Count == 0)
        {
            return;
        }

        string names = string.Join(", ", pending.Select(p => p.Emulator.name));

        if (confirm && !Confirm($"Install {names} to the SD card at {context.Root}?"))
        {
            Console.WriteLine("Nothing was changed.");

            return;
        }

        foreach ((Emulator emulator, EmulatorStatus status) in pending)
        {
            InstallResult result = context.Emulators.Install(device, emulator);

            Console.WriteLine($"Installed {emulator.name} {status.Latest.Tag} as {string.Join(", ", emulator.install)}: " +
                              $"{result.Added} new, {result.Updated} updated, {result.Unchanged} unchanged.");

            if (result.Preserved.Count > 0)
            {
                Console.WriteLine($"Kept {result.Preserved.Count} file(s) from your preserve list: {string.Join(", ", result.Preserved)}");
            }

            if (result.BackupFile != null)
            {
                Console.WriteLine($"The replaced files were backed up to {result.BackupFile}");
            }
        }
    }
}
