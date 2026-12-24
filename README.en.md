<div align="center">

<img src="src/DavinciHub.App/Assets/logo.svg" width="96" alt="">

# DavinciHUB Installer

**Your device. Your system. Your choice.**

Operating systems for the Xiaomi Mi 9T (`davinci`), installed from one window.<br>
The application downloads the image, verifies it and the phone, and writes the system with the official `fastboot`.

[**Download**](https://github.com/flinchiks6/davincihub-installer/releases/latest) · [How to install](#installing-a-system) · [What is checked](#what-is-checked) · [For developers](#for-developers) · [Русский](README.md)

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/home-light-en.png">
  <img src="docs/home-en.png" alt="Home: a phone connected in Fastboot, Ubuntu and Arch Linux available">
</picture>

</div>

## Systems

| | Family | Desktop | Status |
| --- | --- | --- | --- |
| **[Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci)**<br>Ubuntu 24.04 LTS, ARM64 | Linux | GNOME | available |
| **[Arch-Davinci](https://github.com/flinchiks6/Arch-Davinci)**<br>Arch Linux ARM, ARM64 | Linux | KDE Plasma | available, experimental build |

Android ROMs and alternative systems are planned: the application already distinguishes families of systems and ways to install them, but there is no verified system from these families yet.

Arch-Davinci 0.1.0 is built for phones with a Samsung display. The Visionox display variant needs an image with another device tree.

> [!WARNING]
> Installation erases Android and all data on the phone. The application never modifies the Xiaomi bootloader, so Fastboot stays available and you can return to Android by flashing a stock fastboot ROM.

## How it looks

| Choosing a version | Compatibility check |
| --- | --- |
| ![The version, release notes and things to know](docs/version-en.png) | ![Results for the archive and the phone](docs/check-en.png) |
| **Diagnostics** | **Installation** |
| ![Tests of ADB, Fastboot, the phone and the image](docs/diagnostics-en.png) | ![Overall progress, stages and the log](docs/install-en.png) |

The pictures were taken by an automated test with an imitated phone. There is a dark and a light theme, in English and Russian.

## Running

You do not need to install .NET, ADB or Fastboot: everything is in the package.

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

First make a backup, charge the phone and unlock the bootloader with Mi Unlock.

1. **System.** Choose it on the home page or under "Operating systems".
2. **Version.** Press "Download", or drop an existing ZIP on the window. There is no need to extract it.
3. **Phone.** Power it off, hold Volume Down + Power until FASTBOOT appears and connect the cable. A phone running Android with USB debugging can be sent to Fastboot with a button.
4. **Check.** The archive and the phone are checked automatically.
5. **Consent.** Read the plan and confirm the data loss.
6. **Install.** Keep the cable connected until writing ends.
7. **Result.** Reboot the phone with the button. The first boot takes longer than usual.

If something goes wrong, open "Diagnostics": it tests ADB, Fastboot, the connection, the files and the image and collects a report in one file. It never writes to the phone.

## What is checked

**Archive.** ZIP structure, path safety, presence of `uboot.img`, `esp.img`, `rootfs.img` and `SHA256SUMS`, CRC and SHA-256 of every file, image formats and the `xiaomi,davinci` marker inside them, free space, match with the official release. Any error blocks the installation. A file that is not among the official releases gives a warning.

**Phone.** Exactly one device in Fastboot, `product: davinci`, `unlocked: yes`, images fit the partitions, `fastboot` supports the required commands.

**During the installation.** The device is checked again before the images are extracted, after that and before every write. You can cancel until the first write; interrupting `fastboot` later is dangerous, so the button and closing the window are disabled. Success is shown only if the bootloader confirmed every operation.

The sequence for both systems comes from the script [`flash.py`](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py):

```text
fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
```

Arch-Davinci has no flashing script of its own. Its images are built from the same revision of the sources as this script and expect the same partitions: the root on `/dev/sda32` (`userdata`) and the boot partition on `/dev/sda30` (`cache`).

## Application files

| | Linux | Windows |
| --- | --- | --- |
| Logs, settings, temporary images | `~/.local/share/davincihub-installer` | `%LOCALAPPDATA%\DavinciHUB Installer` |
| Downloaded archives | `DavinciHUB` in the downloads directory | `DavinciHUB` in the downloads directory |

The directory for archives and temporary images can be changed in "Settings". Every session has its own file in `logs`; attach it or the diagnostic report when you report a problem.

## For developers

You need the [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) and bash (Git Bash works on Windows).

```bash
dotnet run --project src/DavinciHub.App      # start; adb and fastboot are taken from PATH
scripts/test.sh                              # tests, including the real fastboot against an emulated bootloader
scripts/package.sh linux-x64                 # a package in dist/; for Windows: win-x64
```

| Directory | Contents |
| --- | --- |
| `systems/` | profiles of operating systems and installation scenarios |
| `src/DavinciHub.Core/` | GitHub releases, archives and SHA-256, ADB/Fastboot, installation, diagnostics, log |
| `src/DavinciHub.App/` | Avalonia user interface, MVVM: `Themes/` with the palette and styles, `Components/` with the cards, `Views/` with the pages |
| `tests/` | tests of the logic, the interface and `fastboot`; the pictures in `docs/` are rendered there as well |

<details>
<summary><b>Commands without a window</b></summary>

They never write to the phone:

```text
DavinciHUB-Installer --self-check --online
DavinciHUB-Installer --verify FILE.zip --system ubuntu-davinci-gnome
```

On Windows add `--output result.txt`, because the application has no console.

</details>

<details>
<summary><b>Adding a system</b></summary>

Create `systems/<id>/` with two files modelled on `systems/ubuntu-davinci-gnome/`:

- `system.json`: name, family (`linux`, `android`, `alternative`), description, repository, release search rules (`tagPattern`, `assetPattern`), archive files with compatibility markers, accepted models.
- `install.json`: the way to install in `method`, the `erase` and `flash` steps in order and a link to the official script in `source`. Until the steps are checked against the script, keep `"status": "locked"` and give a `lockReason`.

A system installed by writing images with Fastboot (`fastboot-images`) needs no code. For another process, add a method to `InstallMethod` and its `IInstaller`; tests of its own for the "Diagnostics" page derive from `DiagnosticTest`.

The application validates profiles strictly at startup. Partitions outside the list in `PartitionPolicy.cs` (bootloader, modem, `persist` and others) cannot be reached from JSON.

</details>

<details>
<summary><b>Publishing a version</b></summary>

1. Change `<Version>` in `Directory.Build.props`.
2. Add a `## <version>` section to `CHANGELOG.md`; it becomes the release description.
3. Push to `main` or start the "Build and release" workflow by hand.

GitHub Actions builds and tests the packages on Linux and Windows. A release appears only if both builds succeed and the version is new; earlier releases are never changed. Actions Artifacts are not used.

</details>

## Limitations

- Automated tests use the real `fastboot`, but an emulated bootloader instead of a phone.
- GitHub allows 60 anonymous requests per hour. If the limit is exhausted, set a token in `DAVINCIHUB_GITHUB_TOKEN` or select a local ZIP.

Third-party components and licences: [THIRD-PARTY.md](THIRD-PARTY.md).

> [!NOTE]
> This is an independent project. It is not affiliated with or endorsed by Xiaomi, Canonical and the authors of Ubuntu, or the authors of Arch Linux. Names and logos belong to their owners.

<div align="center"><sub>Made for Mi 9T</sub></div>
