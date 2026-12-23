# DavinciHUB Installer

[Русский](README.md)

A Linux and Windows application that installs Linux on Xiaomi Mi 9T (`davinci`, Snapdragon 730). It downloads and verifies the archive, checks the phone and writes the images with the official `fastboot`.

![Home screen](docs/home-en.png)

| Distribution | Source | Status |
| --- | --- | --- |
| Ubuntu-Davinci GNOME, Ubuntu 24.04 ARM64 | [flinchiks6/Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci) | verification and installation |
| Arch-Davinci KDE Plasma, ARM64 | `flinchiks6/Arch-Davinci` | archive verification only |

Writing Arch-Davinci is disabled on purpose: its repository is private, so there is nothing to check the image-to-partition mapping against.

> **Installation erases Android and all data on the phone.** The application never modifies the Xiaomi bootloader, so Fastboot stays available and you can return to Android by flashing a stock fastboot ROM.

## Running

Download a file from [Releases](https://github.com/flinchiks6/davincihub-installer/releases/latest). You do not need to install .NET, ADB or Fastboot.

**Linux** (x64, X11 or XWayland):

```bash
tar -xzf DavinciHUB-Installer-*-linux-x64.tar.gz
cd DavinciHUB-Installer-*-linux-x64
./DavinciHUB-Installer
```

To access the phone without root, install the udev rule once and reconnect the cable:

```bash
sudo cp 51-davincihub.rules /etc/udev/rules.d/
sudo udevadm control --reload && sudo udevadm trigger
```

**Windows** 10 and 11 (x64): extract the whole ZIP and start `DavinciHUB-Installer.exe`. The file is not signed, so SmartScreen may show a warning: "More info" → "Run anyway". If the phone is not detected in Fastboot, install the [Google USB Driver](https://developer.android.com/studio/run/win-usb) and select "Android Bootloader Interface" for the device.

To check a downloaded file: `sha256sum -c FILE.sha256` on Linux, `Get-FileHash FILE` in PowerShell.

## Installing a system

1. Make a backup, charge the phone and unlock the bootloader with Mi Unlock.
2. Choose a distribution and press Download, or drop an existing ZIP on the window. There is no need to extract it.
3. Wait until the archive is verified.
4. Power the phone off, hold Volume Down + Power and connect the cable. The phone check starts by itself.
5. Open the installation plan, confirm the data loss and keep the cable connected until writing ends.
6. Reboot the phone with the button on the last screen. The first boot takes longer than usual.

![Installation](docs/install-en.png)

## What is checked

**Archive:** ZIP structure, path safety, presence of `uboot.img`, `esp.img`, `rootfs.img` and `SHA256SUMS`, CRC and SHA-256 of every file, image formats and the `xiaomi,davinci` marker inside them, free space, match with the official release. Any error blocks the installation. A file that is not among the official releases gives a warning.

**Phone:** exactly one device in Fastboot, `product: davinci`, `unlocked: yes`, images fit the partitions, `fastboot` supports the required commands.

**During the installation:** the device is checked again before the images are extracted, after that and before every write. You can cancel until the first write; interrupting `fastboot` later is dangerous, so the button and closing the window are disabled. Success is shown only if the bootloader confirmed every operation.

The Ubuntu sequence comes from the official script [`flash.py`](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py):

```text
fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
```

## Application files

| | Linux | Windows |
| --- | --- | --- |
| Logs, settings, temporary images | `~/.local/share/davincihub-installer` | `%LOCALAPPDATA%\DavinciHUB Installer` |
| Downloaded archives | `DavinciHUB` in the downloads directory | `DavinciHUB` in the downloads directory |

Every session has its own file in `logs`. Attach it when you report a problem.

Commands without a window; they never write to the phone:

```text
DavinciHUB-Installer --self-check --online
DavinciHUB-Installer --verify FILE.zip --distro ubuntu-davinci-gnome
```

On Windows add `--output result.txt`, because the application has no console.

## Building

You need the [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) and bash (Git Bash works on Windows).

```bash
dotnet run --project src/DavinciHub.App      # start; adb and fastboot are taken from PATH
dotnet test DavinciHub.slnx                  # tests
scripts/package.sh linux-x64                 # a package in dist/; for Windows: win-x64
```

To include the tests that run the real `fastboot` against an emulated bootloader:

```bash
scripts/platform-tools.sh linux
DAVINCIHUB_TEST_TOOLS=$PWD/platform-tools/linux dotnet test DavinciHub.slnx
```

| Directory | Contents |
| --- | --- |
| `distros/` | distribution profiles and installation scenarios |
| `src/DavinciHub.Core/` | GitHub releases, archives and SHA-256, ADB/Fastboot, installation, log |
| `src/DavinciHub.App/` | Avalonia user interface, MVVM |
| `tests/` | tests of the logic, the interface and `fastboot` |

## Adding a distribution

Create `distros/<id>/` with two files modelled on `distros/ubuntu-davinci-gnome/`. No code changes are needed.

- `distro.json`: name, description, repository, release search rules (`tagPattern`, `assetPattern`), archive files with compatibility markers, accepted models.
- `install.json`: the `erase` and `flash` steps in order and a link to the official script in `source`. Until the steps are checked against the script, keep `"status": "locked"` and give a `lockReason`.

The application validates profiles strictly at startup. Partitions outside the list in `PartitionPolicy.cs` (bootloader, modem, `persist` and others) cannot be reached from JSON.

To enable Arch-Davinci, check the files and release search rules in `distro.json`, copy the steps of the official script to `install.json` and set `"status": "verified"`.

## Publishing a version

1. Change `<Version>` in `Directory.Build.props`.
2. Add a `## <version>` section to `CHANGELOG.md`; it becomes the release description.
3. Push to `main` or start the "Build and release" workflow by hand.

GitHub Actions builds and tests the packages on Linux and Windows. A release appears only if both builds succeed and the version is new; earlier releases are never changed. Actions Artifacts are not used.

## Limitations

- Automated tests use the real `fastboot`, but an emulated bootloader instead of a phone.
- GitHub allows 60 anonymous requests per hour. If the limit is exhausted, set a token in `DAVINCIHUB_GITHUB_TOKEN` or select a local ZIP.

Third-party components and licences: [THIRD-PARTY.md](THIRD-PARTY.md).
