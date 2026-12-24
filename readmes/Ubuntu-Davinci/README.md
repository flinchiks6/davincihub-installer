<div align="center">

<img src="docs/logo.svg" width="96" alt="">

# Ubuntu-Davinci

**Настольная Ubuntu в кармане.**

Ubuntu 24.04 LTS с рабочим столом GNOME для Xiaomi Mi 9T (`davinci`).<br>
Телефон загружает обычный Linux с ядром 7.1, без Android под ним.

[**Скачать**](https://github.com/flinchiks6/Ubuntu-Davinci/releases/tag/ubuntu-gnome-0.1.0) · [Что работает](#что-работает) · [Установка](#установка) · [Сборка](#сборка) · [Сайт](https://flinchiks6.github.io/ubuntu-davinci-site/) · [English](README.en.md)

<img src="docs/desktop.webp" alt="Рабочий стол GNOME на Xiaomi Mi 9T: в терминале Ubuntu 24.04.5 LTS aarch64 и ядро 7.1.0-sm7150fix">

<sub>Настоящий снимок экрана с Mi 9T. Нарисована только рамка телефона.</sub>

</div>

> [!WARNING]
> Это экспериментальный порт. Установка удаляет Android и все данные на телефоне. В версии 0.1.0 нельзя выключать экран: система может зависнуть и потребовать принудительной перезагрузки.

## О системе

| Версия | [0.1.0](https://github.com/flinchiks6/Ubuntu-Davinci/releases/tag/ubuntu-gnome-0.1.0) от 16 декабря 2026 |
| :--- | :--- |
| **Основа** | Ubuntu 24.04 LTS, ARM64 |
| **Рабочий стол** | GNOME 46 на Wayland, экранная клавиатура включена |
| **Ядро** | `7.1.0-sm7150fix`, близкое к mainline |
| **Браузер** | Firefox из репозитория Mozilla |
| **Пользователь** | `ubuntu`, пароль `123123123`. Рабочий стол открывается сам |
| **Архив** | `Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip`, 1,34 ГиБ |

## Как это выглядит

| Сведения о системе | Файлы |
| --- | --- |
| ![Настройки GNOME: Ubuntu 24.04.5 LTS, Xiaomi Mi 9T, 5,4 ГиБ памяти](docs/about.webp) | ![Файлы: разделы телефона, 43,3 ГБ свободно](docs/files.webp) |
| **Системный монитор** | **Рабочий стол** |
| ![Загрузка восьми ядер, память и сеть](docs/monitor.webp) | ![Рабочий стол с док-панелью Ubuntu](docs/wallpaper.webp) |

Все снимки сделаны на телефоне.

## Что работает

| | Состояние | Подробности |
| --- | --- | --- |
| Экран и графика | 🟢 работает | Adreno 618, 1080×2340, 60 Гц, аппаратное ускорение |
| Wi‑Fi | 🟢 работает | 2,4 и 5 ГГц, полная скорость после повторной перезагрузки |
| Звук | 🟢 работает | динамик |
| Батарея и зарядка | 🟢 работает | процент считается по реальному току |
| Автоповорот | 🟢 работает | касания поворачиваются вместе с экраном |
| Bluetooth | 🟡 частично | не выключайте его: это может обрушить систему |
| Яркость | 🟡 частично | при быстром изменении бывают графические артефакты |
| USB OTG | 🟡 частично | устройство видно, только если подключить его до включения телефона |
| Выключение экрана | 🔴&nbsp;не&nbsp;работает | система может зависнуть |
| Камеры, мобильная сеть | ⚪&nbsp;нет&nbsp;данных | |

Работу железа подтвердили на устройстве авторы [исходного порта](https://github.com/SheroAbi/mi9t-mainline-linux), из которого собран образ. Оговорки найдены в версии 0.1.0.

## Установка

Подойдёт Xiaomi Mi 9T (`davinci`) с разблокированным загрузчиком и дисплеем Samsung. Для варианта с дисплеем Visionox нужен образ с другим деревом устройств: с этим изображения может не быть. Mi 9T Pro (`raphael`) не подходит.

Проще всего поставить систему через [**DavinciHUB Installer**](https://github.com/flinchiks6/davincihub-installer/releases/latest) для Windows и Linux. Он сам скачает архив, сверит контрольные суммы, проверит телефон и запишет образы.

1. Сделайте резервную копию, зарядите телефон и разблокируйте загрузчик через Mi Unlock.
2. Запустите DavinciHUB Installer и выберите «Ubuntu-Davinci GNOME».
3. Выключите телефон, зажмите «Громкость вниз» + «Питание» до надписи FASTBOOT и подключите кабель.
4. Дождитесь проверки и подтвердите удаление данных. Не отключайте кабель до конца записи.
5. Перезагрузите телефон кнопкой в программе.

<p align="center">
<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/installer-light-ru.webp">
  <img src="docs/installer-dark-ru.webp" width="720" alt="DavinciHUB Installer: телефон подключён, Ubuntu-Davinci GNOME доступна для установки">
</picture>
</p>

<details>
<summary><b>Установить вручную через fastboot</b></summary>

Нужны [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools). Остановитесь на первой же ошибке.

```bash
unzip Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip -d ubuntu-davinci
cd ubuntu-davinci
sha256sum -c SHA256SUMS            # у каждого файла должно быть OK

fastboot getvar product            # davinci
fastboot getvar unlocked           # yes

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img       # раздела esp на телефоне нет, это не опечатка
fastboot flash userdata rootfs.img
fastboot reboot
```

Порядок взят из скрипта [`flash.py`](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py) исходного порта.

</details>

### Первый запуск

Первая загрузка дольше обычной: система расширяется на весь раздел `userdata`, создаёт ключи SSH и собирает калибровку Wi‑Fi. Затем GNOME откроется сам, под пользователем `ubuntu`.

Пароль этого пользователя в опубликованном образе 0.1.0 — `123123123`. Рабочий стол открывается без него, но `sudo` и вход по SSH без пароля не работают. Сменить пароль можно командой `passwd`. Вход под `root` закрыт.

После этого сделайте две вещи:

1. **Перезагрузите телефон ещё раз.** Калибровка Wi‑Fi применится только после второй загрузки.
2. **Запретите экрану гаснуть.** Откройте терминал и выполните:

   ```bash
   gsettings set org.gnome.desktop.session idle-delay 0
   gsettings set org.gnome.settings-daemon.plugins.power sleep-inactive-battery-type nothing
   gsettings set org.gnome.settings-daemon.plugins.power power-button-action nothing
   ```

## Если что-то пошло не так

| Что случилось | Что делать |
| --- | --- |
| Компьютер не видит телефон в Fastboot | Попробуйте другой кабель и порт. Правило udev для Linux и драйвер для Windows описаны [в инструкции установщика](https://github.com/flinchiks6/davincihub-installer#запуск) |
| Система зависла после выключения экрана | Удерживайте кнопку питания, пока телефон не перезагрузится |
| Wi‑Fi медленный, 5 ГГц почти не работает | Перезагрузите телефон ещё раз |
| Флешка или мышь не определяется | Выключите телефон, подключите устройство и включите снова |
| Нужно вернуть Android | Прошейте заводскую fastboot-прошивку для `davinci`. Загрузчик Xiaomi не изменялся, поэтому Fastboot доступен всегда |

Другую ошибку опишите в [Issues](https://github.com/flinchiks6/Ubuntu-Davinci/issues/new): версия образа, шаги, вывод `journalctl -b`. Личные данные из журнала уберите.

## Как это устроено

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/boot-light-ru.svg">
  <img src="docs/boot-dark-ru.svg" alt="Загрузчик Xiaomi запускает U-Boot из раздела boot, тот запускает systemd-boot и ядро Linux из раздела cache, ядро загружает Ubuntu из раздела userdata">
</picture>

Загрузчик Xiaomi остаётся заводским и запускает U‑Boot так же, как запускал бы ядро Android. Раздел `dtbo` стирается, чтобы настройки Android не применились к U‑Boot. Initramfs нет: драйверы накопителя и ext4 встроены в ядро, и корневой раздел оно подключает само.

## Сборка

Образы собирает GitHub Actions. Ядро собирается отдельно, поэтому образ можно пересобрать без него.

| Шаг | Workflow | Результат |
| :---: | --- | --- |
| 1 | [Build and publish Mi 9T kernel](https://github.com/flinchiks6/Ubuntu-Davinci/actions/workflows/build-kernel.yml) | релиз `davinci-kernel-…` с пакетом ядра |
| 2 | [Build Ubuntu GNOME for Xiaomi Mi 9T](https://github.com/flinchiks6/Ubuntu-Davinci/actions/workflows/build-gnome.yml) | артефакт `ubuntu-gnome-davinci`, хранится 7 дней |
| 3 | [Publish existing Ubuntu GNOME image](https://github.com/flinchiks6/Ubuntu-Davinci/actions/workflows/publish-gnome-release.yml) | релиз с готовым ZIP |

> [!IMPORTANT]
> Для шага 2 выберите в «Use workflow from» ветку [`fix/esp-fat-4k-sector`](https://github.com/flinchiks6/Ubuntu-Davinci/tree/fix/esp-fat-4k-sector). Из неё собрана версия 0.1.0. U‑Boot на Mi 9T ждёт загрузочный раздел с секторами по 4096 байт, а в `main` этого исправления пока нет.

<details>
<summary><b>Собрать свой образ</b></summary>

1. Сделайте fork со всеми ветками и включите в нём Actions.
2. Добавьте секрет `IMAGE_PASSWORD` в Settings → Secrets and variables → Actions. Это пароль пользователя `ubuntu`, не короче 8 символов. В образ попадёт только его хеш. В опубликованном образе 0.1.0 этот пароль — `123123123`. В своей сборке будет тот, который вы запишете в секрет.
3. Запустите сборку ядра: релизы в fork не копируются.
4. Запустите сборку образа и укажите в `kernel_tag` тег релиза с ядром, например `davinci-kernel-49646860702`.
5. Скачайте артефакт со страницы запуска или опубликуйте его шагом 3, указав в `run_id` число из адреса этой страницы.

Собрать всё на своём компьютере с Ubuntu 24.04 можно по [инструкции исходного порта](https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/docs/02-building.md).

</details>

<details>
<summary><b>Версии исходников</b></summary>

| Часть | Источник |
| --- | --- |
| Порт и скрипты сборки | [SheroAbi/mi9t-mainline-linux](https://github.com/SheroAbi/mi9t-mainline-linux/tree/3c7f1c33cef24511f25cdcde338e4f7800cf60ea) @ `3c7f1c33` |
| Ядро | [sm7150-mainline/linux](https://github.com/sm7150-mainline/linux/tree/fd78d17954a86ea6ceb0c535e618ea129e09f8dd) @ `fd78d179` и исправления порта |
| Прошивки устройства | [sm7150-mainline/firmware-xiaomi-davinci](https://github.com/sm7150-mainline/firmware-xiaomi-davinci/tree/7c25d3fe5883f25f8f068e89c6442b4c608835f0) @ `7c25d3fe` |
| U‑Boot | [Gelbpunkt/u-boot](https://github.com/Gelbpunkt/u-boot/tree/70c600c10f8734b8636f7817bf0e1b4c0868c03a) @ `70c600c1` |
| Система | официальный репозиторий Ubuntu Ports, debootstrap |

</details>

## Благодарности

Проект стоит на работе [SheroAbi](https://github.com/SheroAbi/mi9t-mainline-linux), который довёл mainline Linux на Mi 9T до рабочего стола, и сообщества [sm7150-mainline](https://github.com/sm7150-mainline), которое ведёт ядро и прошивки для Snapdragon 730.

**Ещё для Mi 9T:** [Arch-Davinci](https://github.com/flinchiks6/Arch-Davinci) с KDE Plasma и [DavinciHUB Installer](https://github.com/flinchiks6/davincihub-installer), который ставит обе системы.

> [!NOTE]
> Это независимый проект. Он никак не связан с Xiaomi, с Canonical и авторами Ubuntu и не одобрен ими. Названия и логотипы принадлежат их владельцам.

<div align="center"><sub>Made for Mi 9T</sub></div>
