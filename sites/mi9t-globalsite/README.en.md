<div align="center">

<img src="public/mark.svg" width="96" alt="">

# Project Davinci

**Linux on the Xiaomi Mi 9T.**

A catalogue of systems for the `davinci` phone: what already boots, and what is still only an idea.<br>
The site does not promise support. The status on the page is the status of the work.

[**Open the site**](https://flinchiks6.github.io/mi9t-globalsite/) · [Ubuntu](https://github.com/flinchiks6/Ubuntu-Davinci) · [Arch](https://github.com/flinchiks6/Arch-Davinci) · [Installer](https://github.com/flinchiks6/davincihub-installer) · [Русский](README.md)

</div>

## Catalogue

| System | Status | Now |
| --- | --- | --- |
| [Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci) | available | Ubuntu 24.04 LTS, GNOME, image 0.1.0. User `ubuntu`, password `123123123` |
| [Arch-Davinci](https://github.com/flinchiks6/Arch-Davinci) | available | Arch Linux ARM, KDE Plasma, image 0.1.0. The desktop opens as `mi9t` |
| Fedora Linux | planned | no image |
| Android ROMs | planned | catalogue not published |
| Debian | research | no image |
| Windows on ARM | research | no build |

Both finished systems are installed by [DavinciHUB Installer 2.0.0](https://github.com/flinchiks6/davincihub-installer/releases/latest). The old `ubuntu-davinci-install` links are gone: that repository no longer exists.

> [!WARNING]
> Installation erases Android and all data. Only the Xiaomi Mi 9T / Redmi K20 (`davinci`) fits, not the Mi 9T Pro (`raphael`).

## Website

Astro builds the static pages. Russian lives at `/ru/`, English at the root. GitHub Pages serves the site from `/mi9t-globalsite/`, so `astro.config.mjs` sets that `base`. For a local preview at the server root, run `SITE_BASE=/ npm run dev`.

Node.js 22 is required.

```bash
npm ci
npm run dev
npm run check
npm run build
```

The production build is written to `dist/`. A push to `main` publishes the site to GitHub Pages.

The Ubuntu pictures are photographs from the phone. The Arch cover is an illustration, not a screenshot. The Arch image password is not published in this repository.

> [!NOTE]
> This is an independent project. It is not connected with Xiaomi, with Canonical or the authors of Ubuntu, or with Arch Linux, and it is not endorsed by them. Names and logos belong to their owners.

<div align="center"><sub>Made for Mi 9T</sub></div>
