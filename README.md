# EverDrive Updater

`edupdate` keeps the firmware and cores on a Krikzz EverDrive flash cart up to date. It checks
[krikzz.com/pub/support](https://krikzz.com/pub/support/) for the newest release for your cart,
downloads it, and puts it on the cart's SD card. It runs as an interactive menu or from the
command line, on Windows, macOS and Linux.

It is modelled on [pupdate](https://github.com/mattpannella/pupdate), the Analogue Pocket updater.
This project is not affiliated with Krikzz.

## Firmware and cores

On an EverDrive, the FPGA cores and mappers ship inside the firmware package, so one update covers
both. Krikzz uses two package formats, and `edupdate` handles each differently.

| Format | Carts | What `edupdate` does |
|--------|-------|----------------------|
| ZIP | X-series and older carts | Copies the system folder (OS plus cores and mappers) over the one on the SD card. The update is complete when it finishes. |
| EFU | Pro and Core series | Copies the `.efu` file to the SD card. You finish the update by selecting that file in the cart's menu. |

## Supported carts

| ID | Cart | System | Format |
|----|------|--------|--------|
| `ed64-pro` | EverDrive-64 Pro | Nintendo 64 | EFU |
| `ed64-x` | EverDrive-64 X-series (X5/X7) | Nintendo 64 | ZIP |
| `gb-x` | EverDrive-GB X-series (X3/X5/X7) | Game Boy / Game Boy Color | ZIP |
| `gba-pro` | EverDrive-GBA Pro | Game Boy Advance | EFU |
| `gba` | EverDrive-GBA X5 / Mini | Game Boy Advance | ZIP |
| `n8-pro` | EverDrive-N8 Pro | NES / Famicom | EFU |
| `n8` | EverDrive-N8 (original) | NES / Famicom | ZIP |
| `mega-pro` | Mega EverDrive Pro | Mega Drive / Genesis | EFU |
| `mega-core` | Mega EverDrive Core | Mega Drive / Genesis | EFU |
| `mega-x` | Mega EverDrive X3/X5/X7 | Mega Drive / Genesis | ZIP |
| `sms-x` | Master EverDrive X7 | Master System | ZIP |
| `snes-x` | Super EverDrive X-series | SNES / Super Famicom | ZIP |
| `snes-v2` | Super EverDrive v2 | SNES / Super Famicom | ZIP |
| `turbo-pro` | Turbo EverDrive Pro | PC Engine / TurboGrafx-16 | EFU |
| `turbo-core` | Turbo EverDrive Core | PC Engine / TurboGrafx-16 | EFU |
| `turbo-v2` | Turbo EverDrive v2 | PC Engine / TurboGrafx-16 | ZIP |

Carts older than these (EverDrive-MD, Mega EverDrive v1, EverDrive-GB original, Turbo EverDrive v1,
Master EverDrive v1, Super EverDrive v1, EverDrive-64 V2.5/V3) are not supported.

## Getting it

Download the executable for your computer from the
[releases page](https://github.com/Morgoth-Operations/EverDrive-Updater/releases). It is a single
file with nothing else to install. If there is no release for your platform, build it yourself:
see [Building](#building).

## Quick start

1. Put the cart's SD card in your computer.
2. Run `edupdate`. It looks for a mounted EverDrive SD card and works out which cart it belongs to
   from the folders on it. The first time it sees a card it asks you to confirm the cart, then
   opens the menu.
3. Choose **Update firmware and cores**.

You can also copy `edupdate` onto the SD card and run it from there, as with pupdate.

On a blank SD card there is nothing to detect, so name the card and the cart once:

```shell
edupdate update --path /Volumes/EVERDRIVE --device n8-pro
```

The cart is then saved in `edupdate_settings.json` on the card.

On macOS a downloaded build is quarantined. Clear that once with:

```shell
xattr -d com.apple.quarantine /path/to/edupdate
```

## Commands

| Command | What it does |
|---------|--------------|
| `edupdate` | Interactive menu. With `--yes`, or without a terminal, it runs `update` instead. |
| `edupdate update` | Install the newest firmware and cores. |
| `edupdate status` | Show what is on the SD card and what is available. |
| `edupdate changelog` | Show Krikzz's changelog for the cart. `-n 0` shows all of it. |
| `edupdate releases` | List every version available for the cart. |
| `edupdate emulators` | Install or update the cart's emulators. See [Emulators](#emulators). |
| `edupdate devices` | List the supported carts and their IDs. |

Options shared by every command except `devices`:

| Option | Meaning |
|--------|---------|
| `-p`, `--path` | The SD card. Defaults to the folder `edupdate` is in, then to a mounted EverDrive SD card. |
| `-d`, `--device` | The cart ID. Defaults to the saved cart, then to what the SD card looks like. |
| `-y`, `--yes` | Never prompt. For scripts. |

Options for `update`:

| Option | Meaning |
|--------|---------|
| `-r`, `--release` | Install this version instead of the newest, for example `--release 3.10`. |
| `-f`, `--force` | Install even when the card is already up to date. |
| `--no-backup` | Do not back up the files the update replaces. |

Options for `emulators`:

| Option | Meaning |
|--------|---------|
| `-c`, `--check` | Only show what is installed and what is available. |
| `-e`, `--emulator` | Act on one emulator only, for example `--emulator goomba`. |
| `-x`, `--experimental` | Include emulators not confirmed to work with the cart. |
| `-f`, `--force` | Install even when the emulator is already up to date. |

## Emulators

Some carts can launch ROMs of other systems through an emulator stored on the SD card. These
emulators are community projects, not Krikzz's. `edupdate` downloads each one from its author's
GitHub releases and never bundles it.

Emulators are currently set up for the EverDrive-GBA X5 / Mini, which loads them from
`GBASYS/emu/` and picks one by the ROM's extension (`gb.gba` runs `.gb` files).

| Emulator | Systems | Installed as | Status |
|----------|---------|--------------|--------|
| [Goomba Color](https://github.com/Dwedit/goombacolor) | Game Boy, Game Boy Color | `gb.gba`, `gbc.gba` | Recommended by Krikzz |
| [PocketNES](https://github.com/Dwedit/PocketNES) | NES | `nes.gba` | Recommended by Krikzz |
| [S8GBA](https://github.com/FluBBaOfWard/S8GBA) | Master System, Game Gear | `sms.gba`, `gg.gba` | Experimental |
| [NGPGBA](https://github.com/FluBBaOfWard/NGPGBA) | Neo Geo Pocket, Color | `ngp.gba`, `ngc.gba` | Experimental |

The experimental ones are newer successors to the SMSAdvance and NGPAdvance that Krikzz
recommends. They are not confirmed to work with the cart, so they are installed only with
`--experimental`, or when the **Include emulators not confirmed to work with the cart** setting
is on.

The emulators are a separate step from the firmware: `edupdate update` does not touch them.
Installing follows the same rules as a firmware update: identical files are skipped, replaced
files are backed up, and nothing is deleted.

EverDrive-GBA OS versions before 1.13 loaded emulators from `GBASYS/` itself. A `goomba.gba` or
`pocketnes.gba` left there from that time is no longer used.

## What an update changes on the SD card

- **ZIP carts.** Files from the package are written into the system folder. Files that are already
  identical are skipped. Nothing is deleted, so saves, ROMs and your own files stay where they are.
  Files that get replaced are first copied to `edupdate_backups/<cart>_<date>.zip` on the card.
- **EFU carts.** The `.efu` file is copied to the card. The older `.efu` that `edupdate` copied
  before is removed. An `.efu` you copied yourself is never removed.
- **Settings.** `edupdate_settings.json` is written to the card's root.
- **macOS metadata.** On macOS, the hidden `._name` file the system adds beside each file it
  writes to a FAT card is removed, so the cart's file browser does not list it.

`edupdate` cannot read the firmware version an EFU cart is running, because that lives in the cart
and not on the SD card. For those carts, `status` reports which `.efu` file is on the card or was
last copied to it. For ZIP carts, `status` compares the files on the card with the newest package.

## Settings

`edupdate_settings.json`, in the SD card's root. The first four `config` entries are also in the
menu under **Settings**.

| Setting | Default | Meaning |
|---------|---------|---------|
| `backup_before_update` | `true` | Back up files that a ZIP update replaces. |
| `delete_old_firmware_files` | `true` | Remove the older `.efu` after copying a new one. |
| `efu_folder` | `""` | Folder on the SD card for `.efu` files. Empty means the root. |
| `experimental_emulators` | `false` | Also install emulators not confirmed to work with the cart. |
| `device` | `"auto"` | Cart ID, or `auto` to detect it from the SD card. |
| `preserve` | `[]` | Glob patterns, relative to the SD card root, for files an update must not overwrite. `*` matches within one folder and `**` across folders. Example: `"ED64/save_db.txt"`. |
| `base_url` | `https://krikzz.com/pub/support/` | The firmware server. |

## Detecting the cart

Each cart is recognised by folders on its SD card, listed under `detect` in
[devices.json](devices.json). Some carts share a folder: Mega EverDrive Pro and Core both use
`MEGA/`, and Turbo EverDrive Pro and Core both use `edturbo/`. `edupdate` tells them apart by
extra folders only the Pro has, which is a best guess.

The first time `edupdate` sees a card, it shows the cart it detected and asks you to confirm it.
Answer no to pick from the full list. The answer is saved on the card, so it asks only once;
change it later with **Change device** in the menu. With `--yes`, or in a script, nobody can
answer, so the detected cart is used as is: pass `--device` there if you need to be certain.

## Adding or changing a cart

The cart list is [devices.json](devices.json), which is built into the executable. To change it
without rebuilding, put an edited copy named `devices.json` in the SD card's root: it replaces the
built-in list. Each entry has:

| Field | Meaning |
|-------|---------|
| `id`, `name`, `system` | How the cart is named. |
| `type` | `zip` or `efu`. |
| `url` | The cart's folder on the firmware server, relative to `base_url`. |
| `pattern` | Regex for the firmware file names in that folder. Group 1 captures the version. |
| `changelog` | Name of the changelog file in that folder, if there is one. |
| `system_folder` | The cart's system folder on the SD card. |
| `detect` | Paths that all exist on an SD card used with this cart. |
| `notes` | Lines printed after an update, for example upgrade prerequisites. |
| `emulator_folder` | Optional. Folder on the SD card that the cart loads emulators from. |
| `emulators` | Optional. Each has `id`, `name`, `systems`, `repo` (GitHub `owner/name`), `asset` (regex for the release ZIP), `file` (the emulator inside it), `install` (names to install it under), and optionally `prerelease` and `experimental`. |

## Building

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```shell
dotnet build edupdate.csproj
dotnet test tests/edupdate.Tests/edupdate.Tests.csproj
dotnet run --project edupdate.csproj -- status --path /Volumes/EVERDRIVE
```

On macOS and Linux, `./build.sh` builds the single self-contained executable for your computer
and puts it in the repo root as `./edupdate`. It needs nothing else installed to run, so you can
copy it anywhere, including onto the SD card.

```shell
./build.sh
./edupdate
```

To build for another platform, replace `osx-arm64` with it (`win-x64`, `linux-x64`, and so on):

```shell
dotnet publish edupdate.csproj -c Release -r osx-arm64 --self-contained true -o publish
```

Publishing a GitHub release runs [release.yml](.github/workflows/release.yml), which builds the
executables for Windows, macOS and Linux and attaches them to the release.

## Source layout

| Path | Contents |
|------|----------|
| [src/Program.cs](src/Program.cs), [src/partials/](src/partials/) | Entry point, commands and menus |
| [src/options/](src/options/) | Command-line options |
| [src/services/](src/services/) | Catalog, server listings, cart detection, installing, emulators, settings |
| [src/helpers/](src/helpers/) | HTTP, paths and version comparison |
| [src/models/](src/models/) | Data classes |
| [tests/](tests/) | Unit tests |

## Credits

The structure follows [pupdate](https://github.com/mattpannella/pupdate) by Matt Pannella.
Firmware is made and hosted by [Krikzz](https://krikzz.com/).
