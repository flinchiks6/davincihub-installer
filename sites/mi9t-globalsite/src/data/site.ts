export const links = {
  site: "https://github.com/flinchiks6/mi9t-globalsite",
  github: "https://github.com/flinchiks6",
  support: "https://github.com/flinchiks6/mi9t-globalsite/issues",
  installer: "https://github.com/flinchiks6/davincihub-installer",
  installerLatest: "https://github.com/flinchiks6/davincihub-installer/releases/latest",
  installerWin:
    "https://github.com/flinchiks6/davincihub-installer/releases/download/v2.0.0/DavinciHUB-Installer-2.0.0-win-x64.zip",
  installerLinux:
    "https://github.com/flinchiks6/davincihub-installer/releases/download/v2.0.0/DavinciHUB-Installer-2.0.0-linux-x64.tar.gz",
  installerGuide: "https://github.com/flinchiks6/davincihub-installer#запуск",
  platformTools: "https://developer.android.com/tools/releases/platform-tools",
  flashPy:
    "https://github.com/SheroAbi/mi9t-mainline-linux/blob/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py",
  upstream: "https://github.com/SheroAbi/mi9t-mainline-linux",
  ubuntuRepo: "https://github.com/flinchiks6/Ubuntu-Davinci",
  ubuntuRelease: "https://github.com/flinchiks6/Ubuntu-Davinci/releases/tag/ubuntu-gnome-0.1.0",
  ubuntuZip:
    "https://github.com/flinchiks6/Ubuntu-Davinci/releases/download/ubuntu-gnome-0.1.0/Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip",
  archRepo: "https://github.com/flinchiks6/Arch-Davinci",
  archRelease: "https://github.com/flinchiks6/Arch-Davinci/releases/tag/arch-davinci-0.1.0",
  archZip: "https://github.com/flinchiks6/Arch-Davinci/releases/download/arch-davinci-0.1.0/Arch-Davinci-0.1.0.zip"
};

export type Tone = "ok" | "partial" | "bad" | "unknown";

export type Shot = { src: string; alt: string; caption?: string };

export type Issue = { name: string; tone: Tone; note: string };

export type System = {
  slug: string;
  name: string;
  status: "available" | "planned" | "research";
  statusLabel: string;
  desktop: string;
  arch: string;
  summary: string;
  about: string;
  version: string;
  date: string;
  size?: string;
  kernel?: string;
  archive?: string;
  repo: string;
  release?: string;
  zip?: string;
  installName?: string;
  logo: "ubuntu" | "arch" | "none";
  illustration: boolean;
  cover?: { src: string; alt: string };
  shots: Shot[];
  issues: Issue[];
  user?: string;
  password?: string;
  credential?: string;
  warnings: string[];
};

export const systems: System[] = [
  {
    slug: "ubuntu",
    name: "Ubuntu-Davinci",
    status: "available",
    statusLabel: "Доступна",
    desktop: "GNOME",
    arch: "ARM64",
    summary: "Полноценная настольная Ubuntu 24.04 с GNOME на Wayland.",
    about: "Настольная Ubuntu для Xiaomi Mi 9T. Телефон загружает обычный Linux с ядром 7.1, без Android под ним. Это экспериментальный порт, не официальный выпуск Ubuntu.",
    version: "0.1.0",
    date: "16 декабря 2026",
    size: "1,34 ГиБ",
    kernel: "7.1.0-sm7150fix",
    archive: "Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip",
    repo: links.ubuntuRepo,
    release: links.ubuntuRelease,
    zip: links.ubuntuZip,
    installName: "Ubuntu-Davinci GNOME",
    logo: "ubuntu",
    illustration: false,
    shots: [
      { src: "images/ubuntu-desktop.webp", alt: "GNOME на Mi 9T: Ubuntu 24.04.5 LTS и ядро 7.1.0-sm7150fix", caption: "Снимок с телефона. Нарисована только рамка." },
      { src: "images/ubuntu-about.webp", alt: "Настройки GNOME: Ubuntu 24.04.5 LTS, 5,4 ГиБ памяти" },
      { src: "images/ubuntu-files.webp", alt: "Файлы: разделы телефона, 43,3 ГБ свободно" },
      { src: "images/ubuntu-monitor.webp", alt: "Системный монитор: восемь ядер, память и сеть" }
    ],
    issues: [
      { name: "Экран и графика", tone: "ok", note: "Adreno 618, 1080×2340, 60 Гц, аппаратное ускорение" },
      { name: "Wi-Fi", tone: "ok", note: "2,4 и 5 ГГц, полная скорость после повторной перезагрузки" },
      { name: "Звук", tone: "ok", note: "Динамик" },
      { name: "Батарея и зарядка", tone: "ok", note: "Процент считается по реальному току" },
      { name: "Автоповорот", tone: "ok", note: "Касания поворачиваются вместе с экраном" },
      { name: "Bluetooth", tone: "partial", note: "Не выключайте его: система может обрушиться" },
      { name: "Яркость", tone: "partial", note: "При быстром изменении бывают артефакты" },
      { name: "USB OTG", tone: "partial", note: "Устройство видно, только если подключить его до включения" },
      { name: "Выключение экрана", tone: "bad", note: "Система может зависнуть" },
      { name: "Камеры, мобильная сеть", tone: "unknown", note: "Не проверялись" }
    ],
    user: "ubuntu",
    password: "123123123",
    credential: "Рабочий стол открывается сам. Пароль нужен для sudo и SSH. Смените его командой passwd, если телефон будет в сети. Вход под root закрыт.",
    warnings: [
      "Установка удаляет Android и все данные. Подойдёт Xiaomi Mi 9T (davinci) с разблокированным загрузчиком и дисплеем Samsung. На Visionox изображения может не быть. Mi 9T Pro (raphael) не подходит.",
      "В версии 0.1.0 нельзя давать экрану погаснуть: система может зависнуть и потребовать принудительной перезагрузки."
    ]
  },
  {
    slug: "arch",
    name: "Arch-Davinci",
    status: "available",
    statusLabel: "Доступна",
    desktop: "KDE Plasma",
    arch: "ARM64",
    summary: "Arch Linux с KDE Plasma на Wayland и ядром, близким к mainline.",
    about: "Arch Linux ARM с рабочим столом KDE Plasma. Не Android-прошивка: телефон сам загружает Linux 7.1. Экспериментальная сборка, не основная система. Сервера SSH и браузера Chromium в образе нет.",
    version: "0.1.0",
    date: "23 декабря 2026",
    size: "1,77 ГиБ",
    kernel: "7.1.0-sm7150fix",
    archive: "Arch-Davinci-0.1.0.zip",
    repo: links.archRepo,
    release: links.archRelease,
    zip: links.archZip,
    installName: "Arch-Davinci KDE Plasma",
    logo: "arch",
    illustration: true,
    cover: { src: "images/arch-cover-dark.webp", alt: "Рисунок Arch Linux ARM для Mi 9T, не снимок экрана" },
    shots: [],
    issues: [
      { name: "Экран и Plasma", tone: "ok", note: "Только телефоны с дисплеем Samsung" },
      { name: "Графика", tone: "ok", note: "Аппаратное ускорение на Adreno 618" },
      { name: "Wi-Fi", tone: "ok", note: "Калибровка применяется после повторной перезагрузки" },
      { name: "Bluetooth, звук, зарядка", tone: "ok", note: "Работают" },
      { name: "Сон и пробуждение", tone: "partial", note: "Проверены не полностью" },
      { name: "Автоповорот", tone: "bad", note: "Работа датчиков ещё не проверена до конца" },
      { name: "Камеры", tone: "unknown", note: "Ещё не проверялись" }
    ],
    user: "mi9t",
    credential: "Рабочий стол открывается сам, под пользователем mi9t. Пароль этого пользователя в описании образа не опубликован. Сервера SSH нет. Часовой пояс по умолчанию Europe/Tallinn.",
    warnings: [
      "Не используйте 0.1.0 как основную систему. Установка стирает Android и все данные. На дисплее Visionox изображения может не быть: такой образ собирается отдельно.",
      "В тексте релиза ещё сказано, что установка через DavinciHUB отключена. Это устарело: DavinciHUB Installer 2.0.0 ставит Arch."
    ]
  }
];

export const later = [
  { name: "Fedora Linux", note: "Направления нет в виде образа. Скачивать нечего." },
  { name: "Debian", note: "Исследование rootfs на той же загрузочной цепочке. Сборки нет." },
  { name: "Android ROMs", note: "Каталог не опубликован. Сайт не рекомендует конкретную прошивку." },
  { name: "Windows on ARM", note: "Только вопрос. Сборки, драйверов и установки нет." }
];

export function getSystem(slug: string): System | undefined {
  return systems.find((system) => system.slug === slug);
}

export const toneLabel: Record<Tone, string> = {
  ok: "работает",
  partial: "частично",
  bad: "не работает",
  unknown: "нет данных"
};

export const fastbootUbuntu = `unzip Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip -d ubuntu-davinci
cd ubuntu-davinci
sha256sum -c SHA256SUMS

fastboot getvar product
fastboot getvar unlocked

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
fastboot reboot`;

export const fastbootArch = `unzip Arch-Davinci-0.1.0.zip -d arch-davinci
cd arch-davinci
sha256sum -c SHA256SUMS

fastboot getvar product
fastboot getvar unlocked

fastboot erase dtbo
fastboot flash boot uboot.img
fastboot flash cache esp.img
fastboot flash userdata rootfs.img
fastboot reboot`;

export const screenCommands = `gsettings set org.gnome.desktop.session idle-delay 0
gsettings set org.gnome.settings-daemon.plugins.power sleep-inactive-battery-type nothing
gsettings set org.gnome.settings-daemon.plugins.power power-button-action nothing`;
