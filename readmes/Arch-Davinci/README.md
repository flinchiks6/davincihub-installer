<div align="center">

<img src="docs/logo.svg" width="96" alt="">

# Arch-Davinci

**Arch Linux, который помещается в карман.**

Arch Linux ARM с рабочим столом KDE Plasma для Xiaomi Mi 9T (`davinci`).<br>
Не Android-прошивка и не удалённый рабочий стол: телефон сам загружает обычный Linux с ядром 7.1.

[**Скачать**](https://github.com/flinchiks6/Arch-Davinci/releases/tag/arch-davinci-0.1.0) · [Что работает](#что-работает) · [Установка](#установка) · [Сборка](#сборка) · [Планы](#планы) · [English](README.en.md)

<p>
<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/cover-light.webp">
  <img src="docs/cover-dark.webp" alt="Arch Linux ARM, KDE Plasma, Wayland и Linux 7.1 для Xiaomi Mi 9T">
</picture>
</p>

</div>

> [!WARNING]
> Это экспериментальная сборка, не используйте её как основную систему. Установка удаляет Android и все данные на телефоне.

## О системе

| Версия | [0.1.0](https://github.com/flinchiks6/Arch-Davinci/releases/tag/arch-davinci-0.1.0) от 23 декабря 2026 |
| :--- | :--- |
| **Основа** | Arch Linux ARM, AArch64, пакеты через `pacman` |
| **Рабочий стол** | KDE Plasma на Wayland, экранная клавиатура Plasma Keyboard |
| **Ядро** | `7.1.0-sm7150fix`, близкое к mainline |
| **Сеть** | NetworkManager и ModemManager, сервера SSH в образе нет |
| **Архив** | `Arch-Davinci-0.1.0.zip`, 1,77 ГиБ |

## Что работает

| | Состояние | Подробности |
| --- | --- | --- |
| Экран и Plasma | 🟢 работает | только телефоны с дисплеем Samsung |
| Графика | 🟢 работает | аппаратное ускорение на Adreno 618 |
| Wi‑Fi | 🟢 работает | заводская калибровка применяется после повторной перезагрузки |
| Bluetooth, звук, зарядка | 🟢 работают | |
| Сон и пробуждение | 🟡 частично | проверены не полностью |
| Автоповорот | 🔴&nbsp;не&nbsp;работает | работа датчиков ещё не проверена до конца |
| Камеры | ⚪&nbsp;нет&nbsp;данных | ещё не проверялись |

Таблица составлена по проверкам автора на Mi 9T. Если у вас что-то работает иначе, [расскажите](https://github.com/flinchiks6/Arch-Davinci/issues/new).

## Установка

Подойдёт Xiaomi Mi 9T (`davinci`) с разблокированным загрузчиком и дисплеем Samsung. На варианте с дисплеем Visionox изображения может не быть: для него образ [собирается отдельно](#сборка). Mi 9T Pro (`raphael`) не подходит.

Проще всего поставить систему через [**DavinciHUB Installer**](https://github.com/flinchiks6/davincihub-installer/releases/latest) для Windows и Linux. Он сам скачает архив, сверит контрольные суммы, проверит телефон и запишет образы.

1. Сделайте резервную копию, зарядите телефон и разблокируйте загрузчик через Mi Unlock.
2. Запустите DavinciHUB Installer и выберите «Arch-Davinci KDE Plasma».
3. Выключите телефон, зажмите «Громкость вниз» + «Питание» до надписи FASTBOOT и подключите кабель.
4. Дождитесь проверки и подтвердите удаление данных. Не отключайте кабель до конца записи.
5. Перезагрузите телефон кнопкой в программе.

<p align="center">
<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/installer-light-ru.webp">
  <img src="docs/installer-dark-ru.webp" width="720" alt="DavinciHUB Installer: телефон подключён, Arch-Davinci KDE Plasma доступна для установки">
</picture>
</p>

<details>
<summary><b>Установить вручную через fastboot</b></summary>

Нужны [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools). Остановитесь на первой же ошибке.

```bash
unzip Arch-Davinci-0.1.0.zip -d arch-davinci
cd arch-davinci
sha256sum -c SHA256SUMS            # у каждого файла должно быть OK

fastboot getvar product            # davinci
fastboot getvar unlocked           # yes

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img       # раздела esp на телефоне нет, это не опечатка
fastboot flash userdata rootfs.img
fastboot reboot
```

Порядок взят из скрипта [`flash.py`](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py) порта, на котором собран образ. Система ждёт те же разделы: корень на `/dev/sda32` (`userdata`), загрузочный раздел на `/dev/sda30` (`cache`).

</details>

### Первый запуск

Первая загрузка дольше обычной: система расширяется на весь раздел `userdata` и собирает калибровку Wi‑Fi. Затем Plasma откроется сама, под пользователем `mi9t`. Перезагрузите телефон ещё раз, чтобы калибровка Wi‑Fi применилась.

Браузера Chromium в образе нет, его можно поставить из репозиториев. Часовой пояс по умолчанию `Europe/Tallinn`, поменяйте его в настройках Plasma.

## Если что-то пошло не так

| Что случилось | Что делать |
| --- | --- |
| Компьютер не видит телефон в Fastboot | Попробуйте другой кабель и порт. Правило udev для Linux и драйвер для Windows описаны [в инструкции установщика](https://github.com/flinchiks6/davincihub-installer#запуск) |
| Экран остался чёрным или белым | Возможно, в телефоне дисплей Visionox. Прошейте образ с подходящим деревом устройств |
| Wi‑Fi медленный, 5 ГГц почти не работает | Перезагрузите телефон ещё раз |
| Нужно вернуть Android | Прошейте заводскую fastboot-прошивку для `davinci`. Загрузчик Xiaomi не изменялся, поэтому Fastboot доступен всегда |

Другую ошибку опишите в [Issues](https://github.com/flinchiks6/Arch-Davinci/issues/new): версия образа, дисплей телефона, шаги, вывод `journalctl -b`. Личные данные из журнала уберите.

## Как это устроено

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/boot-light-ru.svg">
  <img src="docs/boot-dark-ru.svg" alt="Загрузчик Xiaomi запускает U-Boot из раздела boot, тот запускает systemd-boot и ядро Linux из раздела cache, ядро загружает Arch Linux ARM из раздела userdata">
</picture>

Загрузчик Xiaomi остаётся заводским и запускает U‑Boot так же, как запускал бы ядро Android. Раздел `dtbo` стирается, чтобы настройки Android не применились к U‑Boot. Дальше всё как на обычном компьютере: systemd-boot, ядро, systemd, SDDM и сеанс Plasma.

## Сборка

Образ собирает workflow [Build Arch Linux ARM for Xiaomi Mi 9T](https://github.com/flinchiks6/Arch-Davinci/actions/workflows/build-arch.yml). Он берёт свежий rootfs Arch Linux ARM, ставит Plasma и пакеты для телефона, собирает U‑Boot, проверяет готовые образы и публикует ZIP в релизе.

| Файл | Что делает |
| --- | --- |
| [`image/build-arch-image.sh`](image/build-arch-image.sh) | собирает `esp.img`, `rootfs.img` и контрольные суммы |
| [`image/build-uboot.sh`](image/build-uboot.sh) | собирает U‑Boot и упаковывает его в `uboot.img` |
| [`.github/workflows/build-arch.yml`](.github/workflows/build-arch.yml) | готовит исходники, запускает сборку, проверяет и публикует результат |

> [!IMPORTANT]
> Любой push в ветку `mainline-arch`, даже с правкой текста, запускает сборку и заменяет архив в релизе `arch-davinci-0.1.0`. Ручной запуск тоже его заменяет, поэтому пробуйте изменения в своём fork.

<details>
<summary><b>Собрать свой образ, в том числе для дисплея Visionox</b></summary>

1. Сделайте fork и включите в нём Actions.
2. Добавьте секрет `ARCH_IMAGE_PASSWORD` в Settings → Secrets and variables → Actions. Это пароль пользователя `mi9t`, не короче 8 символов. В образ попадёт только его хеш.
3. Создайте в fork релиз с тегом `build-inputs-1` и приложите к нему оба файла из [такого же релиза здесь](https://github.com/flinchiks6/Arch-Davinci/releases/tag/build-inputs-1): релизы в fork не копируются, а сборка берёт из них ядро и файлы Arch.
4. Запустите workflow вручную. В `release_tag` укажите `build-inputs-1`, в `dtb` выберите дерево устройств:

| Файл | Дисплей |
| --- | --- |
| `davinci-fix.dtb` | Samsung, по умолчанию |
| `davinci-fix-visionox.dtb` | Visionox |

Имя пользователя, имя устройства, часовой пояс, язык и раскладка задаются в начале `build-arch.yml`: `IMAGE_USER`, `IMAGE_HOSTNAME`, `IMAGE_TIMEZONE`, `IMAGE_LOCALE`, `IMAGE_KEYMAP`.

</details>

<details>
<summary><b>Версии исходников</b></summary>

| Часть | Источник |
| --- | --- |
| Порт и файлы устройства | [SheroAbi/mi9t-mainline-linux](https://github.com/SheroAbi/mi9t-mainline-linux/tree/3c7f1c33cef24511f25cdcde338e4f7800cf60ea) @ `3c7f1c33` |
| Ядро | готовый пакет `7.1.0-sm7150fix` из релиза [`build-inputs-1`](https://github.com/flinchiks6/Arch-Davinci/releases/tag/build-inputs-1), SHA-256 проверяется |
| Прошивки устройства | [sm7150-mainline/firmware-xiaomi-davinci](https://github.com/sm7150-mainline/firmware-xiaomi-davinci/tree/7c25d3fe5883f25f8f068e89c6442b4c608835f0) @ `7c25d3fe` |
| U‑Boot | [Gelbpunkt/u-boot](https://github.com/Gelbpunkt/u-boot/tree/70c600c10f8734b8636f7817bf0e1b4c0868c03a) @ `70c600c1` |
| Службы Qualcomm | `qrtr`, `qmic`, `rmtfs`, `tqftpserv`, `pd-mapper`, собираются из PKGBUILD |
| Система | последний rootfs [Arch Linux ARM](https://archlinuxarm.org/) |

</details>

## Планы

- [ ] Починить автоповорот экрана.
- [ ] Проверить сон, пробуждение и расход батареи.
- [ ] Проверить камеры.
- [ ] Сделать систему стабильнее в долгой работе.

## Благодарности

Проект стоит на работе [SheroAbi](https://github.com/SheroAbi/mi9t-mainline-linux), который довёл mainline Linux на Mi 9T до рабочего стола, сообщества [sm7150-mainline](https://github.com/sm7150-mainline), которое ведёт ядро и прошивки для Snapdragon 730, и команд [Arch Linux ARM](https://archlinuxarm.org/) и [KDE](https://kde.org/plasma-desktop/).

**Ещё для Mi 9T:** [Ubuntu-Davinci](https://github.com/flinchiks6/Ubuntu-Davinci) с GNOME и [DavinciHUB Installer](https://github.com/flinchiks6/davincihub-installer), который ставит обе системы.

> [!NOTE]
> Это независимый проект. Он никак не связан с Xiaomi, с авторами Arch Linux, Arch Linux ARM и KDE и не одобрен ими. Названия и логотипы принадлежат их владельцам. Телефон на обложке нарисован, это не фотография.

<div align="center"><sub>Made for Mi 9T</sub></div>
