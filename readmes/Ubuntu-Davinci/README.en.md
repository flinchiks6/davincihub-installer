<div align="center">

<img src="docs/logo.svg" width="96" alt="">

# Ubuntu-Davinci

**Desktop Ubuntu in your pocket.**

Ubuntu 24.04 LTS with the GNOME desktop for the Xiaomi Mi 9T (`davinci`).<br>
The phone boots regular Linux with kernel 7.1 and no Android underneath.

[**Download**](https://github.com/flinchiks6/Ubuntu-Davinci/releases/tag/ubuntu-gnome-0.1.0) · [What works](#what-works) · [Installation](#installation) · [Building](#building) · [Website](https://flinchiks6.github.io/ubuntu-davinci-site/) · [Русский](README.md)

<img src="docs/desktop.webp" alt="GNOME on a Xiaomi Mi 9T: the terminal shows Ubuntu 24.04.5 LTS aarch64 and kernel 7.1.0-sm7150fix">

<sub>A real screenshot from a Mi 9T. Only the phone frame is drawn.</sub>

</div>

> [!WARNING]
> This is an experimental port. Installation erases Android and all data on the phone. In version 0.1.0 the screen must stay on: turning it off can hang the system until a forced reboot.

## About the system

| Version | [0.1.0](https://github.com/flinchiks6/Ubuntu-Davinci/releases/tag/ubuntu-gnome-0.1.0), 16 December 2026 |
| :--- | :--- |
| **Base** | Ubuntu 24.04 LTS, ARM64 |
| **Desktop** | GNOME 46 on Wayland, on-screen keyboard enabled |
| **Kernel** | `7.1.0-sm7150fix`, close to mainline |
| **Browser** | Firefox from the Mozilla repository |
| **User** | `ubuntu`, password `123123123`. The desktop opens on its own |
| **Archive** | `Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip`, 1.34 GiB |

## What it looks like

| System details | Files |
| --- | --- |
| ![GNOME Settings: Ubuntu 24.04.5 LTS, Xiaomi Mi 9T, 5.4 GiB of memory](docs/about.webp) | ![Files: the partitions of the phone, 43.3 GB available](docs/files.webp) |
| **System Monitor** | **Desktop** |
| ![Load of the eight cores, memory and network](docs/monitor.webp) | ![The desktop with the Ubuntu dock](docs/wallpaper.webp) |

All screenshots were taken on the phone.

## What works

| | Status | Details |
| --- | --- | --- |
| Display and graphics | 🟢 works | Adreno 618, 1080×2340, 60 Hz, hardware acceleration |
| Wi‑Fi | 🟢 works | 2.4 and 5 GHz, full speed after one more reboot |
| Audio | 🟢 works | speaker |
| Battery and charging | 🟢 works | the percentage follows the measured current |
| Automatic rotation | 🟢 works | touch input rotates with the screen |
| Bluetooth | 🟡 partly | do not turn it off: this can crash the system |
| Brightness | 🟡 partly | quick changes can cause graphical artifacts |
| USB OTG | 🟡 partly | a device is detected only if connected before the phone is powered on |
| Turning the screen off | 🔴&nbsp;does&nbsp;not&nbsp;work | the system can hang |
| Cameras, mobile network | ⚪&nbsp;no&nbsp;data | |

The authors of the [original port](https://github.com/SheroAbi/mi9t-mainline-linux), which this image is built from, confirmed the hardware on a device. The caveats were found in version 0.1.0.

## Installation

You need a Xiaomi Mi 9T (`davinci`) with an unlocked bootloader and a Samsung display. Phones with a Visionox display need an image with a different device tree: with this one there may be no picture. The Mi 9T Pro (`raphael`) is not supported.

The easiest way is [**DavinciHUB Installer**](https://github.com/flinchiks6/davincihub-installer/releases/latest) for Windows and Linux. It downloads the archive, verifies the checksums, checks the phone and writes the images.

1. Back up your data, charge the phone and unlock the bootloader with Mi Unlock.
2. Start DavinciHUB Installer and choose “Ubuntu-Davinci GNOME”.
3. Turn the phone off, hold Volume Down + Power until FASTBOOT appears and connect the cable.
4. Wait for the checks and confirm that your data will be erased. Keep the cable connected until writing has finished.
5. Reboot the phone with the button in the application.

<p align="center">
<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/installer-light-en.webp">
  <img src="docs/installer-dark-en.webp" width="720" alt="DavinciHUB Installer: the phone is connected and Ubuntu-Davinci GNOME is available">
</picture>
</p>

<details>
<summary><b>Install manually with fastboot</b></summary>

You need the [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools). Stop at the first error.

```bash
unzip Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip -d ubuntu-davinci
cd ubuntu-davinci
sha256sum -c SHA256SUMS            # every file must report OK

fastboot getvar product            # davinci
fastboot getvar unlocked           # yes

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img       # the phone has no esp partition, this is not a typo
fastboot flash userdata rootfs.img
fastboot reboot
```

The order comes from the [`flash.py`](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py) script of the original port.

</details>

### First boot

The first boot takes longer than usual: the system grows to the whole `userdata` partition, creates its SSH keys and prepares the Wi‑Fi calibration. GNOME then opens on its own as the user `ubuntu`.

The password of that user in the published 0.1.0 image is `123123123`. The desktop opens without it, but `sudo` and SSH do not. Change it with `passwd`. The `root` account is locked.

Two things to do after that:

1. **Reboot the phone once more.** The Wi‑Fi calibration takes effect only after the second boot.
2. **Keep the screen from turning off.** Open the terminal and run:

   ```bash
   gsettings set org.gnome.desktop.session idle-delay 0
   gsettings set org.gnome.settings-daemon.plugins.power sleep-inactive-battery-type nothing
   gsettings set org.gnome.settings-daemon.plugins.power power-button-action nothing
   ```

## If something goes wrong

| What happened | What to do |
| --- | --- |
| The computer does not see the phone in Fastboot | Try another cable and port. The udev rule for Linux and the driver for Windows are described [in the installer guide](https://github.com/flinchiks6/davincihub-installer/blob/main/README.en.md#running) |
| The system hangs after the screen was turned off | Hold the power button until the phone reboots |
| Wi‑Fi is slow, 5 GHz barely works | Reboot the phone once more |
| A USB drive or mouse is not detected | Turn the phone off, connect the device and turn the phone on again |
| You want Android back | Flash a stock fastboot ROM for `davinci`. The Xiaomi bootloader was not changed, so Fastboot is always available |

Report anything else in [Issues](https://github.com/flinchiks6/Ubuntu-Davinci/issues/new): the image version, the steps and the output of `journalctl -b`. Remove personal data from the log.

## How it works

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/boot-light-en.svg">
  <img src="docs/boot-dark-en.svg" alt="The Xiaomi bootloader starts U-Boot from the boot partition, which starts systemd-boot and the Linux kernel from the cache partition; the kernel boots Ubuntu from the userdata partition">
</picture>

The Xiaomi bootloader stays stock and starts U‑Boot the way it would start an Android kernel. The `dtbo` partition is erased so that Android settings are not applied to U‑Boot. There is no initramfs: the storage and ext4 drivers are built into the kernel, which mounts the root partition itself.

## Building

GitHub Actions builds the images. The kernel is built separately, so the image can be rebuilt without it.

| Step | Workflow | Result |
| :---: | --- | --- |
| 1 | [Build and publish Mi 9T kernel](https://github.com/flinchiks6/Ubuntu-Davinci/actions/workflows/build-kernel.yml) | a `davinci-kernel-…` release with the kernel package |
| 2 | [Build Ubuntu GNOME for Xiaomi Mi 9T](https://github.com/flinchiks6/Ubuntu-Davinci/actions/workflows/build-gnome.yml) | the `ubuntu-gnome-davinci` artifact, kept for 7 days |
| 3 | [Publish existing Ubuntu GNOME image](https://github.com/flinchiks6/Ubuntu-Davinci/actions/workflows/publish-gnome-release.yml) | a release with the finished ZIP |

> [!IMPORTANT]
> For step 2, choose the [`fix/esp-fat-4k-sector`](https://github.com/flinchiks6/Ubuntu-Davinci/tree/fix/esp-fat-4k-sector) branch in “Use workflow from”. Version 0.1.0 was built from it. U‑Boot on the Mi 9T expects a boot partition with 4096-byte sectors, and `main` does not have this fix yet.

<details>
<summary><b>Build your own image</b></summary>

1. Fork the repository with all branches and enable Actions in the fork.
2. Add the `IMAGE_PASSWORD` secret in Settings → Secrets and variables → Actions. This is the password of the user `ubuntu`, at least 8 characters. Only its hash goes into the image. In the published 0.1.0 image that password is `123123123`. Your own build uses whatever you put in the secret.
3. Run the kernel build: releases are not copied to forks.
4. Run the image build and enter the tag of the kernel release in `kernel_tag`, for example `davinci-kernel-49646860702`.
5. Download the artifact from the run page, or publish it with step 3, using the number from the address of that page as `run_id`.

To build everything on your own Ubuntu 24.04 computer, follow the [guide of the original port](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/docs/02-building.md).

</details>

<details>
<summary><b>Source versions</b></summary>

| Part | Source |
| --- | --- |
| Port and build scripts | [SheroAbi/mi9t-mainline-linux](https://github.com/SheroAbi/mi9t-mainline-linux/tree/3c7f1c33cef24511f25cdcde338e4f7800cf60ea) @ `3c7f1c33` |
| Kernel | [sm7150-mainline/linux](https://github.com/sm7150-mainline/linux/tree/fd78d17954a86ea6ceb0c535e618ea129e09f8dd) @ `fd78d179` plus the fixes of the port |
| Device firmware | [sm7150-mainline/firmware-xiaomi-davinci](https://github.com/sm7150-mainline/firmware-xiaomi-davinci/tree/7c25d3fe5883f25f8f068e89c6442b4c608835f0) @ `7c25d3fe` |
| U‑Boot | [Gelbpunkt/u-boot](https://github.com/Gelbpunkt/u-boot/tree/70c600c10f8734b8636f7817bf0e1b4c0868c03a) @ `70c600c1` |
| System | the official Ubuntu Ports repository, debootstrap |

</details>

## Credits

This project stands on the work of [SheroAbi](https://github.com/SheroAbi/mi9t-mainline-linux), who took mainline Linux on the Mi 9T all the way to a desktop, and of the [sm7150-mainline](https://github.com/sm7150-mainline) community, which maintains the kernel and firmware for the Snapdragon 730.

**More for the Mi 9T:** [Arch-Davinci](https://github.com/flinchiks6/Arch-Davinci) with KDE Plasma, and [DavinciHUB Installer](https://github.com/flinchiks6/davincihub-installer), which installs both systems.

> [!NOTE]
> This is an independent project. It is in no way connected with or endorsed by Xiaomi, Canonical or the authors of Ubuntu. Names and logos belong to their owners.

<div align="center"><sub>Made for Mi 9T</sub></div>
