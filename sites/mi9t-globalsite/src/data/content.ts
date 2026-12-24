export type Lang = "en" | "ru";
export type Tone = "ok" | "partial" | "bad" | "unknown";
export type Status = "available" | "planned" | "research";
export type Text = Record<Lang, string>;

export type Shot = {
  src: string;
  alt: Text;
};

export type Issue = {
  name: Text;
  tone: Tone;
  note: Text;
};

export type Fact = {
  label: Text;
  value: Text;
};

export type System = {
  slug: string;
  status: Status;
  name: string;
  kind: Text;
  summary: Text;
  about: Text;
  version: string;
  when: Text;
  desktop: string;
  archive?: Text;
  repo: string;
  release?: string;
  zip?: string;
  installName?: string;
  illustration: boolean;
  cover?: { dark: string; light: string };
  shots: Shot[];
  boot?: { dark: Text; light: Text; alt: Text };
  facts: Fact[];
  issues: Issue[];
  password?: string;
  user?: string;
  credentialNote?: Text;
  warnings: Text[];
  firstBoot: Text[];
  commands?: Text;
  screenCommands?: string;
  manual?: Text;
};

const platformTools = "https://developer.android.com/tools/releases/platform-tools";
const flashPy =
  "https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py";

export const links = {
  live: "https://flinchiks6.github.io/mi9t-globalsite/",
  siteRepo: "https://github.com/flinchiks6/mi9t-globalsite",
  installer: "https://github.com/flinchiks6/davincihub-installer",
  installerLatest: "https://github.com/flinchiks6/davincihub-installer/releases/latest",
  installerWin:
    "https://github.com/flinchiks6/davincihub-installer/releases/download/v2.0.0/DavinciHUB-Installer-2.0.0-win-x64.zip",
  installerLinux:
    "https://github.com/flinchiks6/davincihub-installer/releases/download/v2.0.0/DavinciHUB-Installer-2.0.0-linux-x64.tar.gz",
  guide: {
    ru: "https://github.com/flinchiks6/davincihub-installer#запуск",
    en: "https://github.com/flinchiks6/davincihub-installer/blob/main/README.en.md#running"
  } satisfies Text,
  upstream: "https://github.com/SheroAbi/mi9t-mainline-linux",
  sm7150: "https://github.com/sm7150-mainline",
  platformTools,
  flashPy
};

export const ui: Record<
  Lang,
  {
    skip: string;
    systems: string;
    install: string;
    device: string;
    github: string;
    otherLang: string;
    otherName: string;
    back: string;
    copy: string;
    copied: string;
    menu: string;
    source: string;
    release: string;
    page: string;
    image: string;
    windows: string;
    linux: string;
    guide: string;
    manual: string;
    works: string;
    feature: string;
    state: string;
    note: string;
    first: string;
    awake: string;
    boots: string;
    downloads: string;
    none: string;
    open: string;
    user: string;
    password: string;
    made: string;
    tone: Record<Tone, string>;
    status: Record<Status, string>;
  }
> = {
  en: {
    skip: "Skip to content",
    systems: "Systems",
    install: "Install",
    device: "Device",
    github: "GitHub",
    otherLang: "RU",
    otherName: "Русский",
    back: "All systems",
    copy: "Copy",
    copied: "Copied",
    menu: "Menu",
    source: "Source",
    release: "Release",
    page: "Details",
    image: "System archive",
    windows: "Windows",
    linux: "Linux",
    guide: "Installer guide",
    manual: "Install manually with fastboot",
    works: "What works",
    feature: "Part",
    state: "State",
    note: "Detail",
    first: "First boot",
    awake: "Keep the screen on",
    boots: "How it boots",
    downloads: "Downloads",
    none: "No public build",
    open: "Open",
    user: "User",
    password: "Password",
    made: "Made for Mi 9T",
    tone: {
      ok: "works",
      partial: "partial",
      bad: "does not work",
      unknown: "no data"
    },
    status: {
      available: "Available",
      planned: "Planned",
      research: "Research"
    }
  },
  ru: {
    skip: "К содержанию",
    systems: "Системы",
    install: "Установка",
    device: "Устройство",
    github: "GitHub",
    otherLang: "EN",
    otherName: "English",
    back: "Все системы",
    copy: "Скопировать",
    copied: "Скопировано",
    menu: "Меню",
    source: "Исходники",
    release: "Релиз",
    page: "Подробнее",
    image: "Архив системы",
    windows: "Windows",
    linux: "Linux",
    guide: "Инструкция установщика",
    manual: "Установить вручную через fastboot",
    works: "Что работает",
    feature: "Часть",
    state: "Состояние",
    note: "Подробности",
    first: "Первый запуск",
    awake: "Чтобы экран не гас",
    boots: "Как это загружается",
    downloads: "Файлы",
    none: "Публичной сборки нет",
    open: "Открыть",
    user: "Пользователь",
    password: "Пароль",
    made: "Made for Mi 9T",
    tone: {
      ok: "работает",
      partial: "частично",
      bad: "не работает",
      unknown: "нет данных"
    },
    status: {
      available: "Есть сборка",
      planned: "Планируется",
      research: "Исследование"
    }
  }
};

export const home = {
  en: {
    title: "Project Davinci — Linux on the Xiaomi Mi 9T",
    description:
      "Ubuntu with GNOME and Arch Linux with KDE Plasma for the Xiaomi Mi 9T. Experimental builds, not official systems.",
    kicker: "Xiaomi Mi 9T · davinci",
    h1: "A Linux desktop",
    h1em: "on the phone.",
    lede: "Ubuntu with GNOME and Arch Linux with KDE Plasma already boot on the Mi 9T. This is not an Android ROM: the phone starts a regular Linux kernel, with no Android underneath.",
    toSystems: "Two systems",
    toInstall: "How to install",
    chips: ["Snapdragon 730", "Adreno 618", "1080×2340"],
    heroAlt:
      "GNOME on a Xiaomi Mi 9T: the terminal shows Ubuntu 24.04.5 LTS aarch64 and kernel 7.1.0-sm7150fix",
    heroCaption: "A real screenshot from a Mi 9T, 16 December 2026. Only the phone frame is drawn.",
    warnTitle: "This erases the phone.",
    warn: "Installation removes Android and everything stored on the device. The Xiaomi bootloader is not changed, so Fastboot stays available and Android can be restored with a stock fastboot ROM for davinci. In Ubuntu 0.1.0 the screen must stay on: turning it off can hang the system until a forced reboot.",
    systemsKicker: "Systems",
    systemsTitle: "Two builds. The rest is not ready.",
    systemsText:
      "Only systems with a public image are shown as available. A planned entry is an idea, not a promise of support.",
    installKicker: "Install",
    installTitle: "One installer for both.",
    installText:
      "DavinciHUB Installer 2.0.0 downloads the archive, checks it and the phone, and writes the system with fastboot. It runs on Windows and Linux.",
    steps: [
      "Back up the phone, charge it, and unlock the bootloader with Mi Unlock.",
      "Start DavinciHUB Installer and choose Ubuntu-Davinci GNOME or Arch-Davinci KDE Plasma.",
      "Power the phone off, hold Volume down and Power until FASTBOOT appears, then connect the cable.",
      "Wait for the checks and confirm the data wipe. Do not unplug the cable until writing finishes.",
      "Reboot the phone with the button in the application."
    ],
    installerAlt: "DavinciHUB Installer: the phone is connected in Fastboot, and Ubuntu and Arch are available",
    installerCaption: "The program itself. The phone frame in its header is drawn, not a product photo.",
    winNote: "Windows x64 · zip",
    linuxNote: "Linux x64 · tar.gz",
    deviceKicker: "Device",
    deviceTitle: "Only the Mi 9T.",
    deviceText:
      "Xiaomi Mi 9T and Redmi K20, codename davinci. Mi 9T Pro (raphael) does not work. The published images are for the Samsung display; a Visionox panel may stay blank.",
    specs: [
      ["Platform", "Qualcomm Snapdragon 730"],
      ["Graphics", "Adreno 618"],
      ["Display", "6.39″ AMOLED · 1080×2340 · 60 Hz"],
      ["Architecture", "ARM64"]
    ],
    matrixKicker: "Field notes",
    matrixTitle: "Tested, or marked unknown.",
    matrixText: "Unknown means it has not been checked. It does not mean supported, and it does not mean broken.",
    laterKicker: "Not built",
    laterTitle: "Ideas without an image.",
    laterText: "These entries stay in the catalogue so the status is visible. They have no download and no installer.",
    independence:
      "This is an independent project. It is not connected with Xiaomi, with Canonical or the authors of Ubuntu, or with Arch Linux, and it is not endorsed by them. Names and logos belong to their owners."
  },
  ru: {
    title: "Project Davinci — Linux на Xiaomi Mi 9T",
    description:
      "Ubuntu с GNOME и Arch Linux с KDE Plasma для Xiaomi Mi 9T. Экспериментальные сборки, не официальные системы.",
    kicker: "Xiaomi Mi 9T · davinci",
    h1: "Настольный Linux",
    h1em: "на телефоне.",
    lede: "Ubuntu с GNOME и Arch Linux с KDE Plasma уже загружаются на Mi 9T. Это не Android-прошивка: телефон запускает обычное ядро Linux, без Android под ним.",
    toSystems: "Две системы",
    toInstall: "Как поставить",
    chips: ["Snapdragon 730", "Adreno 618", "1080×2340"],
    heroAlt:
      "Рабочий стол GNOME на Xiaomi Mi 9T: в терминале Ubuntu 24.04.5 LTS aarch64 и ядро 7.1.0-sm7150fix",
    heroCaption: "Настоящий снимок с Mi 9T, 16 декабря 2026. Нарисована только рамка телефона.",
    warnTitle: "Установка стирает телефон.",
    warn: "Android и все данные будут удалены. Загрузчик Xiaomi не меняется, поэтому Fastboot остаётся доступен, и Android можно вернуть заводской fastboot-прошивкой для davinci. В Ubuntu 0.1.0 нельзя давать экрану погаснуть: система может зависнуть и потребовать принудительной перезагрузки.",
    systemsKicker: "Системы",
    systemsTitle: "Две сборки. Остальное не готово.",
    systemsText:
      "Доступными показаны только системы с публичным образом. Запись «планируется» — это идея, а не обещание поддержки.",
    installKicker: "Установка",
    installTitle: "Обе системы ставит один установщик.",
    installText:
      "DavinciHUB Installer 2.0.0 сам скачает архив, проверит его и телефон и запишет систему через fastboot. Программа есть для Windows и Linux.",
    steps: [
      "Сделайте резервную копию, зарядите телефон и разблокируйте загрузчик через Mi Unlock.",
      "Запустите DavinciHUB Installer и выберите «Ubuntu-Davinci GNOME» или «Arch-Davinci KDE Plasma».",
      "Выключите телефон, зажмите «Громкость вниз» и «Питание», пока не появится FASTBOOT, и подключите кабель.",
      "Дождитесь проверки и подтвердите удаление данных. Не отключайте кабель до конца записи.",
      "Перезагрузите телефон кнопкой в программе."
    ],
    installerAlt: "DavinciHUB Installer: телефон подключён в Fastboot, доступны Ubuntu и Arch",
    installerCaption: "Сама программа. Рамка телефона в её шапке нарисована, это не фотография устройства.",
    winNote: "Windows x64 · zip",
    linuxNote: "Linux x64 · tar.gz",
    deviceKicker: "Устройство",
    deviceTitle: "Только Mi 9T.",
    deviceText:
      "Xiaomi Mi 9T и Redmi K20, кодовое имя davinci. Mi 9T Pro (raphael) не подходит. Опубликованные образы рассчитаны на дисплей Samsung: на варианте Visionox изображения может не быть.",
    specs: [
      ["Платформа", "Qualcomm Snapdragon 730"],
      ["Графика", "Adreno 618"],
      ["Экран", "6,39″ AMOLED · 1080×2340 · 60 Гц"],
      ["Архитектура", "ARM64"]
    ],
    matrixKicker: "Заметки с устройства",
    matrixTitle: "Проверено — или так и написано.",
    matrixText: "«Нет данных» значит, что это не проверяли. Это не поддержка и не поломка.",
    laterKicker: "Без сборки",
    laterTitle: "Идеи, для которых образа нет.",
    laterText: "Эти записи остаются в каталоге, чтобы статус был виден. Скачивать там нечего, и установщик их не ставит.",
    independence:
      "Это независимый проект. Он никак не связан с Xiaomi, с Canonical и авторами Ubuntu, с Arch Linux и не одобрен ими. Названия и логотипы принадлежат их владельцам."
  }
} satisfies Record<Lang, {
  title: string;
  description: string;
  kicker: string;
  h1: string;
  h1em: string;
  lede: string;
  toSystems: string;
  toInstall: string;
  chips: string[];
  heroAlt: string;
  heroCaption: string;
  warnTitle: string;
  warn: string;
  systemsKicker: string;
  systemsTitle: string;
  systemsText: string;
  installKicker: string;
  installTitle: string;
  installText: string;
  steps: string[];
  installerAlt: string;
  installerCaption: string;
  winNote: string;
  linuxNote: string;
  deviceKicker: string;
  deviceTitle: string;
  deviceText: string;
  specs: string[][];
  matrixKicker: string;
  matrixTitle: string;
  matrixText: string;
  laterKicker: string;
  laterTitle: string;
  laterText: string;
  independence: string;
}>;

const ubuntuManual: Text = {
  en: `unzip Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip -d ubuntu-davinci
cd ubuntu-davinci
sha256sum -c SHA256SUMS

fastboot getvar product
fastboot getvar unlocked

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
fastboot reboot`,
  ru: `unzip Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip -d ubuntu-davinci
cd ubuntu-davinci
sha256sum -c SHA256SUMS

fastboot getvar product
fastboot getvar unlocked

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
fastboot reboot`
};

const archManual: Text = {
  en: `unzip Arch-Davinci-0.1.0.zip -d arch-davinci
cd arch-davinci
sha256sum -c SHA256SUMS

fastboot getvar product
fastboot getvar unlocked

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
fastboot reboot`,
  ru: `unzip Arch-Davinci-0.1.0.zip -d arch-davinci
cd arch-davinci
sha256sum -c SHA256SUMS

fastboot getvar product
fastboot getvar unlocked

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
fastboot reboot`
};

export const manualNote: Text = {
  en: `You need the Android Platform Tools. Stop at the first error. product must be davinci, unlocked must be yes, and every line of sha256sum must say OK. The phone has no esp partition: flashing esp.img to cache is intentional. The order comes from flash.py of the original port.`,
  ru: `Нужны Android Platform Tools. Остановитесь на первой же ошибке. product должен быть davinci, unlocked — yes, а у каждой строки sha256sum должно быть OK. Раздела esp на телефоне нет: запись esp.img в cache — не опечатка. Порядок взят из flash.py исходного порта.`
};

export const screenCommands = `gsettings set org.gnome.desktop.session idle-delay 0
gsettings set org.gnome.settings-daemon.plugins.power sleep-inactive-battery-type nothing
gsettings set org.gnome.settings-daemon.plugins.power power-button-action nothing`;

export const systems: System[] = [
  {
    slug: "ubuntu",
    status: "available",
    name: "Ubuntu-Davinci",
    kind: { en: "Ubuntu 24.04 LTS · GNOME", ru: "Ubuntu 24.04 LTS · GNOME" },
    summary: {
      en: "Ubuntu 24.04 LTS with GNOME, already booting on the Mi 9T.",
      ru: "Ubuntu 24.04 LTS с GNOME, уже загружается на Mi 9T."
    },
    about: {
      en: "A desktop Ubuntu for the Xiaomi Mi 9T. The phone boots regular Linux with kernel 7.1 and no Android underneath. It is an experimental port, not an official Ubuntu release. Hardware support on the original port was confirmed by its authors; the limits below were found in image 0.1.0.",
      ru: "Настольная Ubuntu для Xiaomi Mi 9T. Телефон загружает обычный Linux с ядром 7.1, без Android под ним. Это экспериментальный порт, а не официальный выпуск Ubuntu. Работу железа на исходном порте подтвердили его авторы; ограничения ниже найдены в образе 0.1.0."
    },
    version: "0.1.0",
    when: { en: "16 December 2026", ru: "16 декабря 2026" },
    desktop: "GNOME 46 · Wayland",
    archive: {
      en: "Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip · 1.34 GiB",
      ru: "Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip · 1,34 ГиБ"
    },
    repo: "https://github.com/flinchiks6/Ubuntu-Davinci",
    release: "https://github.com/flinchiks6/Ubuntu-Davinci/releases/tag/ubuntu-gnome-0.1.0",
    zip: "https://github.com/flinchiks6/Ubuntu-Davinci/releases/download/ubuntu-gnome-0.1.0/Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip",
    installName: "Ubuntu-Davinci GNOME",
    illustration: false,
    shots: [
      {
        src: "images/ubuntu-about.webp",
        alt: {
          en: "GNOME Settings: Ubuntu 24.04.5 LTS, Xiaomi Mi 9T, 5.4 GiB of memory",
          ru: "Настройки GNOME: Ubuntu 24.04.5 LTS, Xiaomi Mi 9T, 5,4 ГиБ памяти"
        }
      },
      {
        src: "images/ubuntu-files.webp",
        alt: {
          en: "Files: the partitions of the phone, 43.3 GB available",
          ru: "Файлы: разделы телефона, 43,3 ГБ свободно"
        }
      },
      {
        src: "images/ubuntu-monitor.webp",
        alt: {
          en: "System Monitor: load of the eight cores, memory and network",
          ru: "Системный монитор: загрузка восьми ядер, память и сеть"
        }
      },
      {
        src: "images/ubuntu-wallpaper.webp",
        alt: {
          en: "The GNOME desktop with the Ubuntu dock",
          ru: "Рабочий стол GNOME с док-панелью Ubuntu"
        }
      }
    ],
    boot: {
      dark: { en: "images/boot-ubuntu-dark-en.svg", ru: "images/boot-ubuntu-dark-ru.svg" },
      light: { en: "images/boot-ubuntu-light-en.svg", ru: "images/boot-ubuntu-light-ru.svg" },
      alt: {
        en: "The Xiaomi bootloader starts U-Boot from the boot partition, which starts systemd-boot and the Linux kernel from cache, and the kernel mounts Ubuntu from userdata",
        ru: "Загрузчик Xiaomi запускает U-Boot из раздела boot, тот запускает systemd-boot и ядро Linux из раздела cache, ядро загружает Ubuntu из раздела userdata"
      }
    },
    facts: [
      { label: { en: "Base", ru: "Основа" }, value: { en: "Ubuntu 24.04 LTS, ARM64", ru: "Ubuntu 24.04 LTS, ARM64" } },
      { label: { en: "Desktop", ru: "Рабочий стол" }, value: { en: "GNOME 46 on Wayland, on-screen keyboard on", ru: "GNOME 46 на Wayland, экранная клавиатура включена" } },
      { label: { en: "Kernel", ru: "Ядро" }, value: { en: "7.1.0-sm7150fix, close to mainline", ru: "7.1.0-sm7150fix, близкое к mainline" } },
      { label: { en: "Browser", ru: "Браузер" }, value: { en: "Firefox from the Mozilla repository", ru: "Firefox из репозитория Mozilla" } },
      { label: { en: "Login", ru: "Вход" }, value: { en: "GDM opens the desktop by itself. root is locked.", ru: "GDM открывает рабочий стол сам. Вход под root закрыт." } }
    ],
    issues: [
      { name: { en: "Display and graphics", ru: "Экран и графика" }, tone: "ok", note: { en: "Adreno 618, 1080×2340, 60 Hz, hardware acceleration", ru: "Adreno 618, 1080×2340, 60 Гц, аппаратное ускорение" } },
      { name: { en: "Wi-Fi", ru: "Wi-Fi" }, tone: "ok", note: { en: "2.4 and 5 GHz, full speed after one more reboot", ru: "2,4 и 5 ГГц, полная скорость после повторной перезагрузки" } },
      { name: { en: "Audio", ru: "Звук" }, tone: "ok", note: { en: "Speaker", ru: "Динамик" } },
      { name: { en: "Battery and charging", ru: "Батарея и зарядка" }, tone: "ok", note: { en: "The percentage follows the real current", ru: "Процент считается по реальному току" } },
      { name: { en: "Auto-rotation", ru: "Автоповорот" }, tone: "ok", note: { en: "Touches rotate with the screen", ru: "Касания поворачиваются вместе с экраном" } },
      { name: { en: "Bluetooth", ru: "Bluetooth" }, tone: "partial", note: { en: "Do not turn it off: that can crash the system", ru: "Не выключайте его: это может обрушить систему" } },
      { name: { en: "Brightness", ru: "Яркость" }, tone: "partial", note: { en: "Fast changes can leave graphical artifacts", ru: "При быстром изменении бывают графические артефакты" } },
      { name: { en: "USB OTG", ru: "USB OTG" }, tone: "partial", note: { en: "A device is seen only if it was connected before power-on", ru: "Устройство видно, только если подключить его до включения телефона" } },
      { name: { en: "Screen off", ru: "Выключение экрана" }, tone: "bad", note: { en: "The system can hang", ru: "Система может зависнуть" } },
      { name: { en: "Cameras, mobile network", ru: "Камеры, мобильная сеть" }, tone: "unknown", note: { en: "Not checked", ru: "Не проверялись" } }
    ],
    user: "ubuntu",
    password: "123123123",
    credentialNote: {
      en: "The desktop opens without the password. sudo and SSH do not. Change it with passwd. Anyone with this image knows the password, so change it if the phone will be on a network.",
      ru: "Рабочий стол открывается без пароля. sudo и SSH — нет. Сменить его можно командой passwd. Пароль известен всем, у кого есть этот образ, поэтому смените его, если телефон будет в сети."
    },
    warnings: [
      {
        en: "Fits a Xiaomi Mi 9T (davinci) with an unlocked bootloader and a Samsung display. A Visionox panel may show no image with this build. Mi 9T Pro (raphael) does not fit.",
        ru: "Подойдёт Xiaomi Mi 9T (davinci) с разблокированным загрузчиком и дисплеем Samsung. На варианте Visionox изображения может не быть. Mi 9T Pro (raphael) не подходит."
      },
      {
        en: "A build from the main branch is missing the 4096-byte ESP sector fix used by 0.1.0. That fix is on the branch fix/esp-fat-4k-sector. Building is described in the repository README.",
        ru: "Сборка из ветки main не содержит исправления загрузочного раздела с секторами по 4096 байт, с которым собрана версия 0.1.0. Исправление лежит в ветке fix/esp-fat-4k-sector. Как собирать, написано в README репозитория."
      }
    ],
    firstBoot: [
      {
        en: "The first boot takes longer: the system grows to the whole userdata partition, creates SSH keys and prepares the Wi-Fi calibration.",
        ru: "Первая загрузка дольше обычной: система расширяется на весь раздел userdata, создаёт ключи SSH и собирает калибровку Wi-Fi."
      },
      {
        en: "Reboot once more. The Wi-Fi calibration takes effect only after the second boot.",
        ru: "Перезагрузите телефон ещё раз. Калибровка Wi-Fi применится только после второй загрузки."
      }
    ],
    screenCommands,
    manual: ubuntuManual
  },
  {
    slug: "arch-linux",
    status: "available",
    name: "Arch-Davinci",
    kind: { en: "Arch Linux ARM · KDE Plasma", ru: "Arch Linux ARM · KDE Plasma" },
    summary: {
      en: "Arch Linux ARM with KDE Plasma. An experimental image, not a daily system.",
      ru: "Arch Linux ARM с KDE Plasma. Экспериментальная сборка, не основная система."
    },
    about: {
      en: "Arch Linux ARM with the KDE Plasma desktop for the Xiaomi Mi 9T. Not an Android ROM and not a remote desktop: the phone itself boots regular Linux with kernel 7.1. The same kernel and boot chain as Ubuntu-Davinci. There is no SSH server and no Chromium in image 0.1.0.",
      ru: "Arch Linux ARM с рабочим столом KDE Plasma для Xiaomi Mi 9T. Не Android-прошивка и не удалённый рабочий стол: телефон сам загружает обычный Linux с ядром 7.1. Ядро и загрузочная цепочка те же, что у Ubuntu-Davinci. В образе 0.1.0 нет сервера SSH и нет Chromium."
    },
    version: "0.1.0",
    when: { en: "23 December 2026", ru: "23 декабря 2026" },
    desktop: "KDE Plasma · Wayland",
    archive: {
      en: "Arch-Davinci-0.1.0.zip · 1.77 GiB",
      ru: "Arch-Davinci-0.1.0.zip · 1,77 ГиБ"
    },
    repo: "https://github.com/flinchiks6/Arch-Davinci",
    release: "https://github.com/flinchiks6/Arch-Davinci/releases/tag/arch-davinci-0.1.0",
    zip: "https://github.com/flinchiks6/Arch-Davinci/releases/download/arch-davinci-0.1.0/Arch-Davinci-0.1.0.zip",
    installName: "Arch-Davinci KDE Plasma",
    illustration: true,
    cover: { dark: "images/arch-cover-dark.webp", light: "images/arch-cover-light.webp" },
    shots: [],
    boot: {
      dark: { en: "images/boot-arch-dark-en.svg", ru: "images/boot-arch-dark-ru.svg" },
      light: { en: "images/boot-arch-light-en.svg", ru: "images/boot-arch-light-ru.svg" },
      alt: {
        en: "The Xiaomi bootloader starts U-Boot from the boot partition, which starts systemd-boot and the Linux kernel from cache, and the kernel mounts Arch Linux ARM from userdata",
        ru: "Загрузчик Xiaomi запускает U-Boot из раздела boot, тот запускает systemd-boot и ядро Linux из раздела cache, ядро загружает Arch Linux ARM из раздела userdata"
      }
    },
    facts: [
      { label: { en: "Base", ru: "Основа" }, value: { en: "Arch Linux ARM, AArch64, packages through pacman", ru: "Arch Linux ARM, AArch64, пакеты через pacman" } },
      { label: { en: "Desktop", ru: "Рабочий стол" }, value: { en: "KDE Plasma on Wayland, Plasma Keyboard", ru: "KDE Plasma на Wayland, Plasma Keyboard" } },
      { label: { en: "Kernel", ru: "Ядро" }, value: { en: "7.1.0-sm7150fix, close to mainline", ru: "7.1.0-sm7150fix, близкое к mainline" } },
      { label: { en: "Network", ru: "Сеть" }, value: { en: "NetworkManager and ModemManager, no SSH server", ru: "NetworkManager и ModemManager, сервера SSH нет" } },
      { label: { en: "Login", ru: "Вход" }, value: { en: "SDDM opens the desktop as mi9t. Time zone: Europe/Tallinn.", ru: "SDDM открывает рабочий стол как mi9t. Часовой пояс: Europe/Tallinn." } }
    ],
    issues: [
      { name: { en: "Display and Plasma", ru: "Экран и Plasma" }, tone: "ok", note: { en: "Only phones with a Samsung display", ru: "Только телефоны с дисплеем Samsung" } },
      { name: { en: "Graphics", ru: "Графика" }, tone: "ok", note: { en: "Hardware acceleration on Adreno 618", ru: "Аппаратное ускорение на Adreno 618" } },
      { name: { en: "Wi-Fi", ru: "Wi-Fi" }, tone: "ok", note: { en: "Factory calibration takes effect after another reboot", ru: "Заводская калибровка применяется после повторной перезагрузки" } },
      { name: { en: "Bluetooth, audio, charging", ru: "Bluetooth, звук, зарядка" }, tone: "ok", note: { en: "Working", ru: "Работают" } },
      { name: { en: "Suspend and resume", ru: "Сон и пробуждение" }, tone: "partial", note: { en: "Not fully tested", ru: "Проверены не полностью" } },
      { name: { en: "Auto-rotation", ru: "Автоповорот" }, tone: "bad", note: { en: "The sensor path is not fully checked yet", ru: "Работа датчиков ещё не проверена до конца" } },
      { name: { en: "Cameras", ru: "Камеры" }, tone: "unknown", note: { en: "Not checked", ru: "Ещё не проверялись" } }
    ],
    user: "mi9t",
    credentialNote: {
      en: "The desktop opens by itself as mi9t. The password of that user is not published with the image. There is no SSH server. Chromium is not installed; it can be added from the repositories. Change the time zone in Plasma settings.",
      ru: "Рабочий стол открывается сам, под пользователем mi9t. Пароль этого пользователя в описании образа не опубликован. Сервера SSH нет. Chromium не установлен, его можно поставить из репозиториев. Часовой пояс меняется в настройках Plasma."
    },
    warnings: [
      {
        en: "Do not use 0.1.0 as your main system. It fits a Xiaomi Mi 9T (davinci) with an unlocked bootloader and a Samsung display. A Visionox panel may stay blank; that image is built separately. Mi 9T Pro (raphael) does not fit.",
        ru: "Не используйте 0.1.0 как основную систему. Подойдёт Xiaomi Mi 9T (davinci) с разблокированным загрузчиком и дисплеем Samsung. На Visionox изображения может не быть: такой образ собирается отдельно. Mi 9T Pro (raphael) не подходит."
      },
      {
        en: "The 0.1.0 release notes still say DavinciHUB flashing is disabled. That text is out of date: DavinciHUB Installer 2.0.0 installs this system.",
        ru: "В описании релиза 0.1.0 ещё сказано, что установка через DavinciHUB отключена. Этот текст устарел: DavinciHUB Installer 2.0.0 ставит эту систему."
      }
    ],
    firstBoot: [
      {
        en: "The first boot takes longer: the system grows to the whole userdata partition and prepares the Wi-Fi calibration. Plasma then opens as mi9t.",
        ru: "Первая загрузка дольше обычной: система расширяется на весь раздел userdata и собирает калибровку Wi-Fi. Затем Plasma откроется сама, под пользователем mi9t."
      },
      {
        en: "Reboot once more so the Wi-Fi calibration takes effect.",
        ru: "Перезагрузите телефон ещё раз, чтобы калибровка Wi-Fi применилась."
      }
    ],
    manual: archManual
  },
  {
    slug: "fedora",
    status: "planned",
    name: "Fedora Linux",
    kind: { en: "Linux · no image", ru: "Linux · образа нет" },
    summary: {
      en: "A possible ARM64 desktop direction. No device build is published.",
      ru: "Возможное направление настольного ARM64. Сборки для устройства нет."
    },
    about: {
      en: "Fedora is listed as a possible future port. There is no published davinci image, no verified hardware support and no installation package. This page does not mean the phone can run Fedora.",
      ru: "Fedora указана как возможное будущее направление. Опубликованного образа для davinci, проверенной поддержки оборудования и установочного пакета нет. Эта страница не означает, что телефон умеет запускать Fedora."
    },
    version: "—",
    when: { en: "No release", ru: "Релиза нет" },
    desktop: "—",
    repo: "https://github.com/flinchiks6/mi9t-globalsite",
    illustration: false,
    shots: [],
    facts: [],
    issues: [],
    warnings: [],
    firstBoot: []
  },
  {
    slug: "android-roms",
    status: "planned",
    name: "Android ROMs",
    kind: { en: "Android · catalogue not published", ru: "Android · каталог не опубликован" },
    summary: {
      en: "A future index of Android firmware for davinci. Nothing is listed yet.",
      ru: "Будущий указатель Android-прошивок для davinci. Пока в нём ничего нет."
    },
    about: {
      en: "This entry is reserved for a structured index of Android ROMs for the Xiaomi Mi 9T. No catalogue is published, and this site does not recommend a particular ROM.",
      ru: "Эта запись оставлена под структурированный каталог Android-прошивок для Xiaomi Mi 9T. Каталог не опубликован, и сайт не рекомендует конкретную прошивку."
    },
    version: "—",
    when: { en: "No catalogue", ru: "Каталога нет" },
    desktop: "Android",
    repo: "https://github.com/flinchiks6/mi9t-globalsite",
    illustration: false,
    shots: [],
    facts: [],
    issues: [],
    warnings: [],
    firstBoot: []
  },
  {
    slug: "debian",
    status: "research",
    name: "Debian",
    kind: { en: "Linux · research", ru: "Linux · исследование" },
    summary: {
      en: "A possible Debian rootfs on the same boot chain. No image.",
      ru: "Возможный rootfs Debian на той же загрузочной цепочке. Образа нет."
    },
    about: {
      en: "Debian is a research direction for a future ARM64 rootfs on the existing davinci kernel and boot chain. There is no device image and no tested installation method.",
      ru: "Debian рассматривается как направление для будущего ARM64 rootfs на существующем ядре и загрузочной цепочке davinci. Образа устройства и проверенного способа установки нет."
    },
    version: "—",
    when: { en: "Research", ru: "Исследование" },
    desktop: "—",
    repo: "https://github.com/flinchiks6/mi9t-globalsite",
    illustration: false,
    shots: [],
    facts: [],
    issues: [],
    warnings: [],
    firstBoot: []
  },
  {
    slug: "windows-on-arm",
    status: "research",
    name: "Windows on ARM",
    kind: { en: "Research only", ru: "Только исследование" },
    summary: {
      en: "A question, not a port. No build, drivers or installation method.",
      ru: "Вопрос, а не порт. Нет сборки, драйверов и способа установки."
    },
    about: {
      en: "Windows on ARM is an exploratory topic only. There is no published device build, no supported driver set and no validated installation procedure.",
      ru: "Windows on ARM — только исследовательская тема. Опубликованной сборки, набора поддерживаемых драйверов и проверенной процедуры установки нет."
    },
    version: "—",
    when: { en: "Research", ru: "Исследование" },
    desktop: "—",
    repo: "https://github.com/flinchiks6/mi9t-globalsite",
    illustration: false,
    shots: [],
    facts: [],
    issues: [],
    warnings: [],
    firstBoot: []
  }
];

export function getSystem(slug: string): System | undefined {
  return systems.find((system) => system.slug === slug);
}

export const available = systems.filter((system) => system.status === "available");
export const later = systems.filter((system) => system.status !== "available");

export const credit: Text = {
  en: "The port stands on the work of SheroAbi, who brought mainline Linux on the Mi 9T to a desktop, and the sm7150-mainline community, which maintains the kernel and firmware for the Snapdragon 730.",
  ru: "Порт стоит на работе SheroAbi, который довёл mainline Linux на Mi 9T до рабочего стола, и сообщества sm7150-mainline, которое ведёт ядро и прошивки для Snapdragon 730."
};

export { platformTools, flashPy };
