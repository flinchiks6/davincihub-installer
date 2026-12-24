<div align="center">

<img src="src/DavinciHub.App/Assets/logo.svg" width="96" alt="">

# DavinciHUB Installer

**Your device. Your system. Your choice.**

Установка операционных систем на Xiaomi Mi 9T (`davinci`) из одного окна.<br>
Программа сама скачает образ, проверит его и телефон и запишет систему через официальный `fastboot`.

[**Скачать**](https://github.com/flinchiks6/davincihub-installer/releases/latest) · [Как установить](#установка-системы) · [Что проверяется](#что-проверяется) · [Для разработчиков](#для-разработчиков) · [English](README.en.md)

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/home-light-ru.png">
  <img src="docs/home-ru.png" alt="Главная: телефон подключён в Fastboot, доступны Ubuntu и Arch Linux">
</picture>

</div>

## Системы

| | Семейство | Рабочий стол | Состояние |
| --- | --- | --- | --- |
| **[Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci)**<br>Ubuntu 24.04 LTS, ARM64 | Linux | GNOME | доступна |
| **[Arch-Davinci](https://github.com/flinchiks6/Arch-Davinci)**<br>Arch Linux ARM, ARM64 | Linux | KDE Plasma | доступна, экспериментальная сборка |

Android-прошивки и альтернативные ОС в планах: программа уже различает семейства систем и способы установки, но ни одной проверенной системы из этих семейств пока нет.

Arch-Davinci 0.1.0 рассчитана на телефоны с дисплеем Samsung. Для варианта с дисплеем Visionox нужен образ с другим деревом устройств.

> [!WARNING]
> Установка удаляет Android и все данные на телефоне. Загрузчик Xiaomi программа не изменяет, поэтому Fastboot остаётся доступен и на Android можно вернуться, прошив заводскую fastboot-прошивку.

## Как это выглядит

| Выбор версии | Проверка совместимости |
| --- | --- |
| ![Версия, описание релиза и особенности системы](docs/version-ru.png) | ![Результаты проверки архива и телефона](docs/check-ru.png) |
| **Диагностика** | **Установка** |
| ![Проверки ADB, Fastboot, телефона и образа](docs/diagnostics-ru.png) | ![Общий прогресс, этапы и журнал](docs/install-ru.png) |

Снимки сделаны автоматическим тестом с имитацией телефона. Есть тёмная и светлая темы, русский и английский языки.

## Запуск

Устанавливать .NET, ADB или Fastboot не нужно: всё уже внутри пакета.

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

Сначала сделайте резервную копию, зарядите телефон и разблокируйте загрузчик через Mi Unlock.

1. **Система.** Выберите её на главной или на странице «Операционные системы».
2. **Версия.** Нажмите «Скачать» либо перетащите в окно готовый ZIP. Распаковывать его не нужно.
3. **Телефон.** Выключите его, зажмите «Громкость вниз» + «Питание» до надписи FASTBOOT и подключите кабель. Из запущенного Android с отладкой по USB в Fastboot можно перейти кнопкой.
4. **Проверка.** Архив и телефон проверяются сами.
5. **Согласие.** Прочитайте план записи и подтвердите удаление данных.
6. **Установка.** Не отключайте кабель до конца записи.
7. **Итог.** Перезагрузите телефон кнопкой. Первая загрузка дольше обычной.

Если что-то пошло не так, откройте «Диагностику»: она проверит ADB, Fastboot, подключение, файлы и образ и соберёт отчёт в один файл. На телефон она ничего не записывает.

## Что проверяется

**Архив.** Структура ZIP, безопасность путей, наличие `uboot.img`, `esp.img`, `rootfs.img` и `SHA256SUMS`, CRC и SHA-256 каждого файла, формат образов и признак `xiaomi,davinci` внутри них, свободное место, совпадение с официальным релизом. Любая ошибка блокирует установку. Файл, которого нет среди официальных релизов, даёт предупреждение.

**Телефон.** Ровно одно устройство в Fastboot, `product: davinci`, `unlocked: yes`, образы помещаются в разделы, `fastboot` поддерживает нужные команды.

**Во время установки.** Устройство проверяется снова перед распаковкой, после неё и перед каждой записью. Отменить можно до первой записи; после неё прерывать `fastboot` опасно, поэтому кнопка и закрытие окна отключаются. Успех показывается, только если загрузчик подтвердил каждую операцию.

Последовательность для обеих систем взята из скрипта [`flash.py`](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py):

```text
fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
```

У Arch-Davinci своего скрипта прошивки нет. Его образы собраны на той же версии исходников, что и этот скрипт, и ждут те же разделы: корень на `/dev/sda32` (`userdata`), загрузочный раздел на `/dev/sda30` (`cache`).

## Файлы программы

| | Linux | Windows |
| --- | --- | --- |
| Журналы, настройки, временные образы | `~/.local/share/davincihub-installer` | `%LOCALAPPDATA%\DavinciHUB Installer` |
| Скачанные архивы | `DavinciHUB` в папке загрузок | `DavinciHUB` в папке загрузок |

Папку для архивов и временных образов можно сменить в «Настройках». Каждый сеанс пишется в отдельный файл в `logs`; при ошибке приложите его или диагностический отчёт к обращению.

## Для разработчиков

Нужны [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) и bash (в Windows подойдёт Git Bash).

```bash
dotnet run --project src/DavinciHub.App      # запуск; adb и fastboot берутся из PATH
scripts/test.sh                              # тесты, включая настоящий fastboot с эмулятором загрузчика
scripts/package.sh linux-x64                 # готовый пакет в dist/, для Windows: win-x64
```

| Каталог | Содержимое |
| --- | --- |
| `systems/` | профили операционных систем и сценарии установки |
| `src/DavinciHub.Core/` | релизы GitHub, архивы и SHA-256, ADB/Fastboot, установка, диагностика, журнал |
| `src/DavinciHub.App/` | интерфейс на Avalonia, MVVM: `Themes/` с палитрой и стилями, `Components/` с карточками, `Views/` со страницами |
| `tests/` | тесты логики, интерфейса и работы с `fastboot`; снимки для `docs/` делаются там же |

<details>
<summary><b>Команды без окна</b></summary>

На телефон ничего не записывают:

```text
DavinciHUB-Installer --self-check --online
DavinciHUB-Installer --verify FILE.zip --system ubuntu-davinci-gnome
```

В Windows добавьте `--output result.txt`: у программы нет консоли.

</details>

<details>
<summary><b>Как добавить систему</b></summary>

Создайте `systems/<id>/` с двумя файлами по образцу `systems/ubuntu-davinci-gnome/`:

- `system.json`: название, семейство (`linux`, `android`, `alternative`), описание, репозиторий, правила поиска релиза (`tagPattern`, `assetPattern`), файлы архива с признаками совместимости, допустимые модели.
- `install.json`: способ установки в `method`, шаги `erase` и `flash` по порядку и ссылка на официальный скрипт в `source`. Пока шаги не сверены со скриптом, оставьте `"status": "locked"` и укажите `lockReason`.

Системе, которая ставится записью образов через Fastboot (`fastboot-images`), код не нужен. Для другого процесса добавьте способ в `InstallMethod` и его реализацию `IInstaller`; свои проверки для страницы «Диагностика» наследуются от `DiagnosticTest`.

Программа строго проверяет профиль при запуске. Разделы вне списка в `PartitionPolicy.cs` (загрузчик, модем, `persist` и другие) недоступны из JSON.

</details>

<details>
<summary><b>Как выпустить версию</b></summary>

1. Измените `<Version>` в `Directory.Build.props`.
2. Добавьте раздел `## <версия>` в `CHANGELOG.md`: он станет описанием релиза.
3. Отправьте изменения в `main` или запустите workflow «Build and release» вручную.

GitHub Actions собирает и проверяет пакеты в Linux и Windows. Релиз появляется, только если обе сборки успешны и такой версии ещё не было; прежние релизы не изменяются. Actions Artifacts не используются.

</details>

## Ограничения

- Автоматические тесты проходят с настоящим `fastboot`, но с эмулятором загрузчика вместо телефона.
- GitHub разрешает 60 анонимных запросов в час. Если лимит исчерпан, задайте токен в `DAVINCIHUB_GITHUB_TOKEN` или выберите локальный ZIP.

Сторонние компоненты и лицензии: [THIRD-PARTY.md](THIRD-PARTY.md).

> [!NOTE]
> Это независимый проект. Он никак не связан с Xiaomi, с Canonical и авторами Ubuntu, с авторами Arch Linux и не одобрен ими. Названия и логотипы принадлежат их владельцам.

<div align="center"><sub>Made for Mi 9T</sub></div>
