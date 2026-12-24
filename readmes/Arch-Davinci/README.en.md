<div align="center">

<img src="docs/logo.svg" width="96" alt="">

# Arch-Davinci

**Arch Linux that fits in your pocket.**

Arch Linux ARM with the KDE Plasma desktop for the Xiaomi Mi 9T (`davinci`).<br>
Not an Android ROM and not a remote desktop: the phone itself boots regular Linux with kernel 7.1.

[**Download**](https://github.com/flinchiks6/Arch-Davinci/releases/tag/arch-davinci-0.1.0) · [What works](#what-works) · [Installation](#installation) · [Building](#building) · [Roadmap](#roadmap) · [Русский](README.md)

<p>
<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/cover-light.webp">
  <img src="docs/cover-dark.webp" alt="Arch Linux ARM, KDE Plasma, Wayland and Linux 7.1 for the Xiaomi Mi 9T">
</picture>
</p>

</div>

> [!WARNING]
> This is an experimental build, not meant for daily use. Installation erases Android and all data on the phone.

## About the system

| Version | [0.1.0](https://github.com/flinchiks6/Arch-Davinci/releases/tag/arch-davinci-0.1.0), 23 December 2026 |
| :--- | :--- |
| **Base** | Arch Linux ARM, AArch64, packages through `pacman` |
| **Desktop** | KDE Plasma on Wayland, Plasma Keyboard on the screen |
| **Kernel** | `7.1.0-sm7150fix`, close to mainline |
| **Network** | NetworkManager and ModemManager, no SSH server in the image |
| **Archive** | `Arch-Davinci-0.1.0.zip`, 1.77 GiB |

## What works

| | Status | Details |
| --- | --- | --- |
| Display and Plasma | 🟢 works | only phones with a Samsung display |
| Graphics | 🟢 works | hardware acceleration on the Adreno 618 |
| Wi‑Fi | 🟢 works | the factory calibration takes effect after one more reboot |
| Bluetooth, audio, charging | 🟢 work | |
| Suspend and resume | 🟡 partly | not fully tested |
| Automatic rotation | 🔴&nbsp;does&nbsp;not&nbsp;work | the sensor chain still needs testing |
| Cameras | ⚪&nbsp;no&nbsp;data | not tested yet |

The table comes from the author's tests on a Mi 9T. If something behaves differently for you, [let us know](https://github.com/flinchiks6/Arch-Davinci/issues/new).

## Installation

You need a Xiaomi Mi 9T (`davinci`) with an unlocked bootloader and a Samsung display. On phones with a Visionox display there may be no picture: they need [an image of their own](#building). The Mi 9T Pro (`raphael`) is not supported.

The easiest way is [**DavinciHUB Installer**](https://github.com/flinchiks6/davincihub-installer/releases/latest) for Windows and Linux. It downloads the archive, verifies the checksums, checks the phone and writes the images.

1. Back up your data, charge the phone and unlock the bootloader with Mi Unlock.
2. Start DavinciHUB Installer and choose “Arch-Davinci KDE Plasma”.
3. Turn the phone off, hold Volume Down + Power until FASTBOOT appears and connect the cable.
4. Wait for the checks and confirm that your data will be erased. Keep the cable connected until writing has finished.
5. Reboot the phone with the button in the application.

<p align="center">
<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/installer-light-en.webp">
  <img src="docs/installer-dark-en.webp" width="720" alt="DavinciHUB Installer: the phone is connected and Arch-Davinci KDE Plasma is available">
</picture>
</p>

<details>
<summary><b>Install manually with fastboot</b></summary>

You need the [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools). Stop at the first error.

```bash
unzip Arch-Davinci-0.1.0.zip -d arch-davinci
cd arch-davinci
sha256sum -c SHA256SUMS            # every file must report OK

fastboot getvar product            # davinci
fastboot getvar unlocked           # yes

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img       # the phone has no esp partition, this is not a typo
fastboot flash userdata rootfs.img
fastboot reboot
```

The order comes from the [`flash.py`](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py) script of the port this image is built on. The system expects the same partitions: root on `/dev/sda32` (`userdata`) and the boot partition on `/dev/sda30` (`cache`).

</details>

### First boot

The first boot takes longer than usual: the system grows to the whole `userdata` partition and prepares the Wi‑Fi calibration. Plasma then opens on its own as the user `mi9t`. Reboot the phone once more so that the Wi‑Fi calibration takes effect.

The image does not include Chromium; install it from the repositories. The default time zone is `Europe/Tallinn`; change it in the Plasma settings.

## If something goes wrong

| What happened | What to do |
| --- | --- |
| The computer does not see the phone in Fastboot | Try another cable and port. The udev rule for Linux and the driver for Windows are described [in the installer guide](https://github.com/flinchiks6/davincihub-installer/blob/main/README.en.md#running) |
| The screen stays black or white | The phone may have a Visionox display. Flash an image with the matching device tree |
| Wi‑Fi is slow, 5 GHz barely works | Reboot the phone once more |
| You want Android back | Flash a stock fastboot ROM for `davinci`. The Xiaomi bootloader was not changed, so Fastboot is always available |

Report anything else in [Issues](https://github.com/flinchiks6/Arch-Davinci/issues/new): the image version, the display of the phone, the steps and the output of `journalctl -b`. Remove personal data from the log.

## How it works

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/boot-light-en.svg">
  <img src="docs/boot-dark-en.svg" alt="The Xiaomi bootloader starts U-Boot from the boot partition, which starts systemd-boot and the Linux kernel from the cache partition; the kernel boots Arch Linux ARM from the userdata partition">
</picture>

The Xiaomi bootloader stays stock and starts U‑Boot the way it would start an Android kernel. The `dtbo` partition is erased so that Android settings are not applied to U‑Boot. From there it is an ordinary computer: systemd-boot, the kernel, systemd, SDDM and the Plasma session.

## Building

The image is built by the [Build Arch Linux ARM for Xiaomi Mi 9T](https://github.com/flinchiks6/Arch-Davinci/actions/workflows/build-arch.yml) workflow. It takes the current Arch Linux ARM rootfs, installs Plasma and the packages for the phone, builds U‑Boot, checks the finished images and publishes the ZIP in the release.

| File | What it does |
| --- | --- |
| [`image/build-arch-image.sh`](image/build-arch-image.sh) | builds `esp.img`, `rootfs.img` and the checksums |
| [`image/build-uboot.sh`](image/build-uboot.sh) | builds U‑Boot and packs it into `uboot.img` |
| [`.github/workflows/build-arch.yml`](.github/workflows/build-arch.yml) | prepares the sources, runs the build, checks and publishes the result |

> [!IMPORTANT]
> Every push to the `mainline-arch` branch, even a text change, starts a build and replaces the archive in the `arch-davinci-0.1.0` release. A manual run replaces it too, so try your changes in a fork.

<details>
<summary><b>Build your own image, including one for the Visionox display</b></summary>

1. Fork the repository and enable Actions in the fork.
2. Add the `ARCH_IMAGE_PASSWORD` secret in Settings → Secrets and variables → Actions. This is the password of the user `mi9t`, at least 8 characters. Only its hash goes into the image.
3. Create a release with the tag `build-inputs-1` in the fork and attach both files from [the same release here](https://github.com/flinchiks6/Arch-Davinci/releases/tag/build-inputs-1): releases are not copied to forks, and the build takes the kernel and the Arch files from them.
4. Run the workflow manually. Enter `build-inputs-1` in `release_tag` and choose the device tree in `dtb`:

| File | Display |
| --- | --- |
| `davinci-fix.dtb` | Samsung, the default |
| `davinci-fix-visionox.dtb` | Visionox |

The user name, host name, time zone, language and keyboard layout are set at the top of `build-arch.yml`: `IMAGE_USER`, `IMAGE_HOSTNAME`, `IMAGE_TIMEZONE`, `IMAGE_LOCALE`, `IMAGE_KEYMAP`.

</details>

<details>
<summary><b>Source versions</b></summary>

| Part | Source |
| --- | --- |
| Port and device files | [SheroAbi/mi9t-mainline-linux](https://github.com/SheroAbi/mi9t-mainline-linux/tree/3c7f1c33cef24511f25cdcde338e4f7800cf60ea) @ `3c7f1c33` |
| Kernel | the prebuilt `7.1.0-sm7150fix` package from the [`build-inputs-1`](https://github.com/flinchiks6/Arch-Davinci/releases/tag/build-inputs-1) release, checked by SHA-256 |
| Device firmware | [sm7150-mainline/firmware-xiaomi-davinci](https://github.com/sm7150-mainline/firmware-xiaomi-davinci/tree/7c25d3fe5883f25f8f068e89c6442b4c608835f0) @ `7c25d3fe` |
| U‑Boot | [Gelbpunkt/u-boot](https://github.com/Gelbpunkt/u-boot/tree/70c600c10f8734b8636f7817bf0e1b4c0868c03a) @ `70c600c1` |
| Qualcomm services | `qrtr`, `qmic`, `rmtfs`, `tqftpserv`, `pd-mapper`, built from PKGBUILDs |
| System | the latest [Arch Linux ARM](https://archlinuxarm.org/) rootfs |

</details>

## Roadmap

- [ ] Fix automatic screen rotation.
- [ ] Test suspend, resume and power consumption.
- [ ] Test the cameras.
- [ ] Improve long-term stability.

## Credits

This project stands on the work of [SheroAbi](https://github.com/SheroAbi/mi9t-mainline-linux), who took mainline Linux on the Mi 9T all the way to a desktop, of the [sm7150-mainline](https://github.com/sm7150-mainline) community, which maintains the kernel and firmware for the Snapdragon 730, and of the [Arch Linux ARM](https://archlinuxarm.org/) and [KDE](https://kde.org/plasma-desktop/) teams.

**More for the Mi 9T:** [Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci) with GNOME, and [DavinciHUB Installer](https://github.com/flinchiks6/davincihub-installer), which installs both systems.

> [!NOTE]
> This is an independent project. It is in no way connected with or endorsed by Xiaomi or the authors of Arch Linux, Arch Linux ARM and KDE. Names and logos belong to their owners. The phone on the cover is an illustration, not a photograph.

<div align="center"><sub>Made for Mi 9T</sub></div>
