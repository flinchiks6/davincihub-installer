# Changelog

The section of a version becomes the description of its GitHub Release.

## 1.1.0

### Русский

Добавлена установка Arch-Davinci KDE Plasma на Xiaomi Mi 9T (`davinci`).

- Архив Arch-Davinci скачивается, проверяется и записывается так же, как Ubuntu: `dtbo`, `boot`, `cache`, `userdata`.
- Сборка Arch-Davinci 0.1.0 экспериментальная и рассчитана на телефоны с дисплеем Samsung. Перед установкой прочитайте ограничения на странице системы.

**Какой файл скачать:** `linux-x64.tar.gz` для Linux, `win-x64.zip` для Windows 10 и 11. Рядом лежат контрольные суммы SHA-256.

### English

Arch-Davinci KDE Plasma can now be installed on Xiaomi Mi 9T (`davinci`).

- The Arch-Davinci archive is downloaded, verified and written in the same way as Ubuntu: `dtbo`, `boot`, `cache`, `userdata`.
- Arch-Davinci 0.1.0 is experimental and built for phones with a Samsung display. Read the limitations on the page of the system before installing.

**Which file to download:** `linux-x64.tar.gz` for Linux, `win-x64.zip` for Windows 10 and 11. SHA-256 checksums are next to them.

## 1.0.0

### Русский

Первая версия: установка Linux на Xiaomi Mi 9T (`davinci`) из одного окна.

- Ubuntu-Davinci GNOME: скачивание релиза, проверка и прошивка по официальной последовательности.
- Arch-Davinci KDE Plasma: проверка архива. Запись на телефон отключена, пока сценарий не сверен с официальным скриптом.
- ZIP можно скачать в программе, выбрать на диске или перетащить в окно. Распаковывать его не нужно.
- Проверка архива: структура, пути, обязательные образы, CRC, SHA-256, совместимость с davinci, свободное место, совпадение с релизом на GitHub.
- Проверка телефона: Fastboot, модель, разблокировка загрузчика, размеры разделов.
- Запись начинается только после подтверждения. Первая же ошибка останавливает установку, причина видна в окне и в журнале.
- Живой журнал с подробным режимом, копированием и сохранением в TXT.
- Русский и английский интерфейс. ADB и Fastboot уже внутри пакета.

**Какой файл скачать:** `linux-x64.tar.gz` для Linux, `win-x64.zip` для Windows 10 и 11. Рядом лежат контрольные суммы SHA-256.

### English

The first version: install Linux on Xiaomi Mi 9T (`davinci`) from a single window.

- Ubuntu-Davinci GNOME: download, verification and flashing in the official order.
- Arch-Davinci KDE Plasma: archive verification. Writing to the phone is disabled until the scenario is checked against the official script.
- Download the ZIP in the application, select it on disk or drop it on the window. There is no need to extract it.
- Archive checks: structure, paths, required images, CRC, SHA-256, compatibility with davinci, free space, match with the GitHub release.
- Phone checks: Fastboot, model, unlocked bootloader, partition sizes.
- Writing starts only after confirmation. The first error stops the installation; the reason is shown in the window and in the log.
- Live log with a detailed mode, copying and saving to TXT.
- Russian and English interface. ADB and Fastboot are included.

**Which file to download:** `linux-x64.tar.gz` for Linux, `win-x64.zip` for Windows 10 and 11. SHA-256 checksums are next to them.
