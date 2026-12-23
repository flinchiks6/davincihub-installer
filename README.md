# DavinciHUB Installer

[English](README.en.md)

Программа для Linux и Windows, которая ставит Linux на Xiaomi Mi 9T (`davinci`, Snapdragon 730): скачивает и проверяет архив, проверяет телефон и записывает образы через официальный `fastboot`.

![Главный экран](docs/home-ru.png)

| Дистрибутив | Источник | Состояние |
| --- | --- | --- |
| Ubuntu-Davinci GNOME, Ubuntu 24.04 ARM64 | [flinchiks6/Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci) | проверка и установка |
| Arch-Davinci KDE Plasma, ARM64 | `flinchiks6/Arch-Davinci` | только проверка архива |

Запись Arch-Davinci отключена намеренно: репозиторий закрыт, поэтому соответствие образов и разделов не с чем сверить.

> **Установка удаляет Android и все данные на телефоне.** Загрузчик Xiaomi программа не изменяет, поэтому Fastboot остаётся доступен и на Android можно вернуться, прошив заводскую fastboot-прошивку.

## Запуск

Скачайте файл со страницы [Releases](https://github.com/flinchiks6/davincihub-installer/releases/latest). Устанавливать .NET, ADB или Fastboot не нужно.

**Linux** (x64, X11 или XWayland):

```bash
tar -xzf DavinciHUB-Installer-*-linux-x64.tar.gz
cd DavinciHUB-Installer-*-linux-x64
./DavinciHUB-Installer
```

Чтобы программа видела телефон без root, один раз установите правило udev и переподключите кабель:

```bash
sudo cp 51-davincihub.rules /etc/udev/rules.d/
sudo udevadm control --reload && sudo udevadm trigger
```

**Windows** 10 и 11 (x64): распакуйте ZIP целиком и запустите `DavinciHUB-Installer.exe`. Файл не подписан, поэтому SmartScreen может показать предупреждение: «Подробнее» → «Выполнить в любом случае». Если телефон в Fastboot не определяется, установите [Google USB Driver](https://developer.android.com/studio/run/win-usb) и выберите для устройства «Android Bootloader Interface».

Проверить скачанный файл: `sha256sum -c ИМЯ_ФАЙЛА.sha256` в Linux, `Get-FileHash ИМЯ_ФАЙЛА` в PowerShell.

## Установка системы

1. Сделайте резервную копию, зарядите телефон и разблокируйте загрузчик через Mi Unlock.
2. Выберите дистрибутив и нажмите «Скачать» либо перетащите в окно готовый ZIP. Распаковывать его не нужно.
3. Дождитесь проверки архива.
4. Выключите телефон, зажмите «Громкость вниз» + «Питание» и подключите кабель. Проверка телефона начнётся сама.
5. Откройте план установки, подтвердите удаление данных и не отключайте кабель до конца записи.
6. Перезагрузите телефон кнопкой на последнем экране. Первая загрузка дольше обычной.

![Установка](docs/install-ru.png)

## Что проверяется

**Архив:** структура ZIP, безопасность путей, наличие `uboot.img`, `esp.img`, `rootfs.img` и `SHA256SUMS`, CRC и SHA-256 каждого файла, формат образов и признак `xiaomi,davinci` внутри них, свободное место, совпадение с официальным релизом. Любая ошибка блокирует установку. Файл, которого нет среди официальных релизов, даёт предупреждение.

**Телефон:** ровно одно устройство в Fastboot, `product: davinci`, `unlocked: yes`, образы помещаются в разделы, `fastboot` поддерживает нужные команды.

**Во время установки:** устройство проверяется снова перед распаковкой, после неё и перед каждой записью. Отменить можно до первой записи; после неё прерывать `fastboot` опасно, поэтому кнопка и закрытие окна отключаются. Успех показывается, только если загрузчик подтвердил каждую операцию.

Последовательность для Ubuntu взята из официального скрипта [`flash.py`](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py):

```text
fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
```

## Файлы программы

| | Linux | Windows |
| --- | --- | --- |
| Журналы, настройки, временные образы | `~/.local/share/davincihub-installer` | `%LOCALAPPDATA%\DavinciHUB Installer` |
| Скачанные архивы | `DavinciHUB` в папке загрузок | `DavinciHUB` в папке загрузок |

Каждый сеанс пишется в отдельный файл в `logs`. При ошибке приложите его к обращению.

Команды без окна, на телефон ничего не записывают:

```text
DavinciHUB-Installer --self-check --online
DavinciHUB-Installer --verify FILE.zip --distro ubuntu-davinci-gnome
```

В Windows добавьте `--output result.txt`: у программы нет консоли.

## Сборка

Нужны [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) и bash (в Windows подойдёт Git Bash).

```bash
dotnet run --project src/DavinciHub.App      # запуск; adb и fastboot берутся из PATH
dotnet test DavinciHub.slnx                  # тесты
scripts/package.sh linux-x64                 # готовый пакет в dist/, для Windows: win-x64
```

Тесты с настоящим `fastboot` и эмулятором загрузчика включаются так:

```bash
scripts/platform-tools.sh linux
DAVINCIHUB_TEST_TOOLS=$PWD/platform-tools/linux dotnet test DavinciHub.slnx
```

| Каталог | Содержимое |
| --- | --- |
| `distros/` | профили дистрибутивов и сценарии установки |
| `src/DavinciHub.Core/` | релизы GitHub, архивы и SHA-256, ADB/Fastboot, установка, журнал |
| `src/DavinciHub.App/` | интерфейс на Avalonia, MVVM |
| `tests/` | тесты логики, интерфейса и работы с `fastboot` |

## Новый дистрибутив

Создайте `distros/<id>/` с двумя файлами по образцу `distros/ubuntu-davinci-gnome/`. Код менять не нужно.

- `distro.json`: название, описание, репозиторий, правила поиска релиза (`tagPattern`, `assetPattern`), файлы архива с признаками совместимости, допустимые модели.
- `install.json`: шаги `erase` и `flash` по порядку и ссылка на официальный скрипт в `source`. Пока шаги не сверены со скриптом, оставьте `"status": "locked"` и укажите `lockReason`.

Программа строго проверяет профиль при запуске. Разделы вне списка в `PartitionPolicy.cs` (загрузчик, модем, `persist` и другие) недоступны из JSON.

Чтобы включить Arch-Davinci, сверьте файлы и правила поиска релиза в `distro.json`, перенесите шаги из официального скрипта в `install.json` и поставьте `"status": "verified"`.

## Выпуск версии

1. Измените `<Version>` в `Directory.Build.props`.
2. Добавьте раздел `## <версия>` в `CHANGELOG.md`: он станет описанием релиза.
3. Отправьте изменения в `main` или запустите workflow «Build and release» вручную.

GitHub Actions собирает и проверяет пакеты в Linux и Windows. Релиз появляется, только если обе сборки успешны и такой версии ещё не было; прежние релизы не изменяются. Actions Artifacts не используются.

## Ограничения

- Автоматические тесты проходят с настоящим `fastboot`, но с эмулятором загрузчика вместо телефона.
- GitHub разрешает 60 анонимных запросов в час. Если лимит исчерпан, задайте токен в `DAVINCIHUB_GITHUB_TOKEN` или выберите локальный ZIP.

Сторонние компоненты и лицензии: [THIRD-PARTY.md](THIRD-PARTY.md).
