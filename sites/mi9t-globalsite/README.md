# DavinciHUB

Официальная страница альтернативных систем для Xiaomi Mi 9T (`davinci`): прошивки, загрузки, установщик и документация.

Сайт: [flinchiks6.github.io/mi9t-globalsite](https://flinchiks6.github.io/mi9t-globalsite/)

## Разделы

- **Главная** — DavinciHUB и доступные системы.
- **Прошивки** — Ubuntu-Davinci и Arch-Davinci: версии, железо, известные ограничения и установка.
- **Загрузки** — архивы релизов и DavinciHUB Installer 2.0.0.
- **Wiki** — подготовка телефона, установка, восстановление Android, проблемы и сборка.

Факты берутся из README и GitHub Releases репозиториев [Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci), [Arch-Davinci](https://github.com/flinchiks6/Arch-Davinci) и [davincihub-installer](https://github.com/flinchiks6/davincihub-installer). Непроверенное железо так и подписано.

## Сборка

Нужны Node.js 22 и npm.

```bash
npm ci
npm run dev
npm run build
```

GitHub Pages публикует `dist/` из ветки `main`. Базовый путь — `/mi9t-globalsite/`.

Визуальный слой: Tailwind CSS 4, шрифт Geist, переходы страниц Astro, набор заголовка через GSAP SplitText и плавный скролл Lenis только на главной.

## Независимость

Независимый проект. Не связан с Xiaomi, Canonical и Arch Linux и ими не одобрен.
