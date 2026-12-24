<div align="center">

<img src="public/mark.svg" width="96" alt="">

# Project Davinci

**Linux на Xiaomi Mi 9T.**

Каталог систем для телефона `davinci`: что уже загружается, а что пока только идея.<br>
Сайт не обещает поддержку. Статус на странице — это и есть статус работы.

[**Открыть сайт**](https://flinchiks6.github.io/mi9t-globalsite/) · [Ubuntu](https://github.com/flinchiks6/Ubuntu-Davinci) · [Arch](https://github.com/flinchiks6/Arch-Davinci) · [Установщик](https://github.com/flinchiks6/davincihub-installer) · [English](README.en.md)

</div>

## Каталог

| Система | Статус | Сейчас |
| --- | --- | --- |
| [Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci) | есть сборка | Ubuntu 24.04 LTS, GNOME, образ 0.1.0. Пользователь `ubuntu`, пароль `123123123` |
| [Arch-Davinci](https://github.com/flinchiks6/Arch-Davinci) | есть сборка | Arch Linux ARM, KDE Plasma, образ 0.1.0. Рабочий стол открывается как `mi9t` |
| Fedora Linux | планируется | образа нет |
| Android ROMs | планируется | каталог не опубликован |
| Debian | исследование | образа нет |
| Windows on ARM | исследование | сборки нет |

Обе готовые системы ставит [DavinciHUB Installer 2.0.0](https://github.com/flinchiks6/davincihub-installer/releases/latest). Старые ссылки на `ubuntu-davinci-install` больше не используются: того репозитория нет.

> [!WARNING]
> Установка стирает Android и все данные. Подойдёт только Xiaomi Mi 9T / Redmi K20 (`davinci`), не Mi 9T Pro (`raphael`).

## Сайт

Статические страницы собирает Astro. Русская версия живёт в `/ru/`, английская — в корне. GitHub Pages отдаёт сайт по адресу `/mi9t-globalsite/`, поэтому в `astro.config.mjs` задан этот `base`. Для локального просмотра с корня сервера можно запустить `SITE_BASE=/ npm run dev`.

Нужен Node.js 22.

```bash
npm ci
npm run dev
npm run check
npm run build
```

Готовый сайт появляется в `dist/`. Публикация на GitHub Pages запускается сама при push в `main`.

Картинки Ubuntu — снимки с телефона. Обложка Arch — рисунок, не скриншот. Пароль Arch в этом репозитории не публикуется.

> [!NOTE]
> Это независимый проект. Он никак не связан с Xiaomi, с Canonical и авторами Ubuntu, с Arch Linux и не одобрен ими. Названия и логотипы принадлежат их владельцам.

<div align="center"><sub>Made for Mi 9T</sub></div>
