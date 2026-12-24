import { fastbootArch, fastbootUbuntu, screenCommands } from "./site";

export type Block =
  | { type: "p"; text: string }
  | { type: "ul"; items: string[] }
  | { type: "code"; code: string }
  | { type: "note"; tone: "warn" | "info"; text: string }
  | { type: "table"; headers: string[]; rows: string[][] };

export type Article = {
  slug: string;
  title: string;
  description: string;
  category: string;
  order: number;
  sections: { id: string; title: string; blocks: Block[] }[];
};

export const articles: Article[] = [
  {
    slug: "start",
    title: "Начало работы",
    description: "Что такое DavinciHUB и какая система уже загружается на Mi 9T.",
    category: "Начало работы",
    order: 1,
    sections: [
      {
        id: "what",
        title: "Что это",
        blocks: [
          { type: "p", text: "DavinciHUB — независимая платформа альтернативных систем для Xiaomi Mi 9T и Redmi K20, кодовое имя davinci. Сейчас загружаются две системы: Ubuntu-Davinci с GNOME и Arch-Davinci с KDE Plasma." },
          { type: "p", text: "Это не Android-прошивки. Телефон запускает обычное ядро Linux 7.1, без Android под ним. Проект не связан с Xiaomi, Canonical и Arch Linux и ими не одобрен." }
        ]
      },
      {
        id: "choose",
        title: "Что выбрать",
        blocks: [
          { type: "ul", items: [
            "Ubuntu-Davinci 0.1.0 — Ubuntu 24.04 LTS, GNOME 46, Firefox, SSH. Экран нельзя гасить.",
            "Arch-Davinci 0.1.0 — Arch Linux ARM, KDE Plasma, pacman. Сервера SSH нет. Не для ежедневного использования.",
            "Обе ставятся одной программой: DavinciHUB Installer 2.0.0."
          ] }
        ]
      },
      {
        id: "device",
        title: "Какой телефон подходит",
        blocks: [
          { type: "note", tone: "warn", text: "Только Xiaomi Mi 9T / Redmi K20 (davinci). Mi 9T Pro (raphael) не подходит. Опубликованные образы рассчитаны на дисплей Samsung. На Visionox изображения может не быть." }
        ]
      }
    ]
  },
  {
    slug: "prepare",
    title: "Подготовка устройства",
    description: "Копия данных, разблокировка загрузчика и вход в Fastboot.",
    category: "Подготовка устройства",
    order: 2,
    sections: [
      {
        id: "backup",
        title: "Перед началом",
        blocks: [
          { type: "ul", items: [
            "Скопируйте фото, переписки и всё, что нельзя потерять. Установка стирает Android и данные.",
            "Зарядите телефон.",
            "Разблокируйте загрузчик через Mi Unlock. Это отдельный шаг Xiaomi, DavinciHUB его не делает и загрузчик не меняет."
          ] },
          { type: "note", tone: "warn", text: "Разблокировка загрузчика на Xiaomi обычно стирает данные ещё до установки Linux." }
        ]
      },
      {
        id: "tools",
        title: "Что нужно на компьютере",
        blocks: [
          { type: "p", text: "Проще всего поставить систему через DavinciHUB Installer для Windows или Linux. Он сам скачает архив и вызовет fastboot." },
          { type: "p", text: "Для ручной установки нужны Android Platform Tools: в комплекте есть adb и fastboot." }
        ]
      },
      {
        id: "fastboot",
        title: "Режим Fastboot",
        blocks: [
          { type: "p", text: "Выключите телефон, зажмите «Громкость вниз» и «Питание», пока не появится надпись FASTBOOT, и подключите кабель. В установщике должны быть видны продукт davinci и разблокированный загрузчик." }
        ]
      }
    ]
  },
  {
    slug: "install-ubuntu",
    title: "Установка Ubuntu",
    description: "Как поставить Ubuntu-Davinci 0.1.0 и что сделать после первой загрузки.",
    category: "Установка Ubuntu",
    order: 3,
    sections: [
      {
        id: "image",
        title: "Образ",
        blocks: [
          { type: "p", text: "Версия 0.1.0 от 16 декабря 2026. Архив Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip, 1,34 ГиБ. Ubuntu 24.04 LTS, GNOME 46 на Wayland, ядро 7.1.0-sm7150fix, Firefox из репозитория Mozilla." },
          { type: "note", tone: "warn", text: "В версии 0.1.0 нельзя давать экрану погаснуть. Система может зависнуть, и тогда нужна принудительная перезагрузка." }
        ]
      },
      {
        id: "installer",
        title: "Через DavinciHUB Installer",
        blocks: [
          { type: "ul", items: [
            "Запустите DavinciHUB Installer 2.0.0 и выберите «Ubuntu-Davinci GNOME».",
            "Подключите телефон в Fastboot.",
            "Дождитесь проверки и подтвердите удаление данных. Не отключайте кабель до конца записи.",
            "Перезагрузите телефон кнопкой в программе."
          ] }
        ]
      },
      {
        id: "manual",
        title: "Вручную через fastboot",
        blocks: [
          { type: "p", text: "Остановитесь на первой ошибке. product должен быть davinci, unlocked — yes, у каждой строки sha256sum должно быть OK. Раздела esp на телефоне нет: запись esp.img в cache — не опечатка. Порядок взят из flash.py исходного порта." },
          { type: "code", code: fastbootUbuntu }
        ]
      },
      {
        id: "login",
        title: "Пароль и первый запуск",
        blocks: [
          { type: "p", text: "Первая загрузка дольше обычной: система расширяется на весь раздел userdata, создаёт ключи SSH и собирает калибровку Wi-Fi. Затем GNOME откроется сам, под пользователем ubuntu." },
          { type: "p", text: "Пароль опубликованного образа 0.1.0 — 123123123. Без него не работают sudo и вход по SSH. Сменить пароль: passwd. Вход под root закрыт." },
          { type: "p", text: "Перезагрузите телефон ещё раз, чтобы калибровка Wi-Fi применилась. Затем запретите экрану гаснуть:" },
          { type: "code", code: screenCommands }
        ]
      }
    ]
  },
  {
    slug: "install-arch",
    title: "Установка Arch",
    description: "Как поставить экспериментальный Arch-Davinci 0.1.0 с KDE Plasma.",
    category: "Установка Arch",
    order: 4,
    sections: [
      {
        id: "image",
        title: "Образ",
        blocks: [
          { type: "p", text: "Версия 0.1.0 от 23 декабря 2026. Архив Arch-Davinci-0.1.0.zip, 1,77 ГиБ. Arch Linux ARM, KDE Plasma на Wayland, ядро 7.1.0-sm7150fix. Chromium не установлен, сервера SSH нет." },
          { type: "note", tone: "warn", text: "Это тестовая сборка, не основная система. В тексте релиза ещё сказано, что установка через DavinciHUB отключена. Это устарело: установщик 2.0.0 ставит Arch." }
        ]
      },
      {
        id: "installer",
        title: "Через DavinciHUB Installer",
        blocks: [
          { type: "ul", items: [
            "Выберите «Arch-Davinci KDE Plasma».",
            "Подключите телефон в Fastboot и подтвердите удаление данных.",
            "Не отключайте кабель, пока запись не закончится.",
            "Перезагрузите телефон кнопкой в программе."
          ] }
        ]
      },
      {
        id: "manual",
        title: "Вручную через fastboot",
        blocks: [
          { type: "p", text: "Те же проверки, что и для Ubuntu. Корень окажется на userdata (/dev/sda32), загрузочный раздел — на cache (/dev/sda30)." },
          { type: "code", code: fastbootArch }
        ]
      },
      {
        id: "login",
        title: "Первый запуск",
        blocks: [
          { type: "p", text: "Первая загрузка дольше: система расширяется на userdata и собирает калибровку Wi-Fi. Plasma откроется сама, под пользователем mi9t. Перезагрузите телефон ещё раз, чтобы калибровка применилась." },
          { type: "p", text: "Пароль пользователя mi9t в описании образа не опубликован. Часовой пояс по умолчанию Europe/Tallinn, его меняют в настройках Plasma. Chromium можно поставить из репозиториев." }
        ]
      }
    ]
  },
  {
    slug: "restore",
    title: "Восстановление Android",
    description: "Как вернуть заводскую систему. Загрузчик Xiaomi не изменялся.",
    category: "Восстановление Android",
    order: 5,
    sections: [
      {
        id: "how",
        title: "Вернуть Android",
        blocks: [
          { type: "p", text: "DavinciHUB не перезаписывает загрузчик Xiaomi. Fastboot остаётся доступен. Чтобы вернуть Android, прошейте заводскую fastboot-прошивку именно для davinci, не для raphael." },
          { type: "ul", items: [
            "Выключите телефон и войдите в Fastboot: «Громкость вниз» + «Питание».",
            "Используйте официальный прошивочный пакет для Mi 9T / Redmi K20 (davinci) и инструкцию к нему.",
            "После заводской прошивки данные Linux будут стёрты вместе с разделом userdata."
          ] },
          { type: "note", tone: "info", text: "Если экран чёрный, это ещё не значит, что Fastboot пропал. Подключите кабель и проверьте fastboot devices." }
        ]
      }
    ]
  },
  {
    slug: "troubleshoot",
    title: "Решение проблем",
    description: "Чёрный экран, зависший Ubuntu, медленный Wi-Fi и телефон, который не виден в Fastboot.",
    category: "Решение проблем",
    order: 6,
    sections: [
      {
        id: "table",
        title: "Что делать",
        blocks: [
          { type: "table", headers: ["Что случилось", "Что делать"], rows: [
            ["Компьютер не видит телефон в Fastboot", "Другой кабель и порт. На Linux нужно правило udev, на Windows — драйвер. Оба описаны в инструкции установщика."],
            ["Ubuntu зависла после выключения экрана", "Удерживайте питание, пока телефон не перезагрузится. Затем запретите экрану гаснуть."],
            ["Wi-Fi медленный, 5 ГГц почти не работает", "Перезагрузите телефон ещё раз. Калибровка применяется со второй загрузки."],
            ["Флешка или мышь не видны в Ubuntu", "Выключите телефон, подключите устройство и включите снова. Горячее подключение не работает."],
            ["Экран чёрный или белый после Arch", "Возможно, в телефоне дисплей Visionox. Нужен образ с другим деревом устройств."],
            ["Нужно вернуть Android", "Заводская fastboot-прошивка для davinci. Загрузчик не менялся."]
          ] }
        ]
      },
      {
        id: "report",
        title: "Если это другое",
        blocks: [
          { type: "p", text: "Опишите проблему в Issues репозитория системы: версия образа, дисплей телефона, шаги и вывод journalctl -b. Личные данные из журнала уберите." }
        ]
      }
    ]
  },
  {
    slug: "hardware",
    title: "Совместимость оборудования",
    description: "Что проверено на Ubuntu 0.1.0 и Arch 0.1.0. Непроверенное так и отмечено.",
    category: "Совместимость оборудования",
    order: 7,
    sections: [
      {
        id: "device",
        title: "Платформа",
        blocks: [
          { type: "p", text: "Qualcomm Snapdragon 730, Adreno 618, экран 6,39″ AMOLED, 1080×2340, 60 Гц, ARM64. Подтверждение работы железа на исходном порте принадлежит его авторам. Ограничения ниже найдены в опубликованных образах." }
        ]
      },
      {
        id: "ubuntu",
        title: "Ubuntu 0.1.0",
        blocks: [
          { type: "table", headers: ["Часть", "Состояние", "Подробности"], rows: [
            ["Экран и графика", "работает", "Adreno 618, аппаратное ускорение"],
            ["Wi-Fi", "работает", "полная скорость после второй загрузки"],
            ["Звук, батарея, зарядка, автоповорот", "работает", ""],
            ["Bluetooth", "частично", "выключение может обрушить систему"],
            ["Яркость", "частично", "быстрые изменения оставляют артефакты"],
            ["USB OTG", "частично", "только если подключено до включения"],
            ["Выключение экрана", "не работает", "система может зависнуть"],
            ["Камеры, мобильная сеть", "нет данных", "не проверялись"]
          ] }
        ]
      },
      {
        id: "arch",
        title: "Arch 0.1.0",
        blocks: [
          { type: "table", headers: ["Часть", "Состояние", "Подробности"], rows: [
            ["Экран и Plasma", "работает", "только дисплей Samsung"],
            ["Графика, Wi-Fi, Bluetooth, звук, зарядка", "работает", "Wi-Fi — после второй загрузки"],
            ["Сон и пробуждение", "частично", "проверены не полностью"],
            ["Автоповорот", "не работает", "датчики не проверены до конца"],
            ["Камеры", "нет данных", "ещё не проверялись"]
          ] }
        ]
      }
    ]
  },
  {
    slug: "build",
    title: "Сборка систем",
    description: "Как устроены готовые образы и чего нельзя делать при своей сборке.",
    category: "Сборка систем",
    order: 8,
    sections: [
      {
        id: "ubuntu",
        title: "Ubuntu",
        blocks: [
          { type: "p", text: "Образ собирает GitHub Actions: сначала ядро, затем GNOME-образ, затем публикация уже готового архива. Версия 0.1.0 собрана из ветки fix/esp-fat-4k-sector. В main этого исправления нет: U-Boot на Mi 9T ждёт загрузочный раздел с секторами по 4096 байт." },
          { type: "note", tone: "warn", text: "Не собирайте образ из main, пока туда не попало исправление ESP. Подробные шаги — в README репозитория Ubuntu-Davinci." },
          { type: "p", text: "Пароль своей сборки задаётся секретом IMAGE_PASSWORD. В опубликованном образе 0.1.0 пароль ubuntu — 123123123." }
        ]
      },
      {
        id: "arch",
        title: "Arch",
        blocks: [
          { type: "p", text: "Образ собирает workflow Build Arch Linux ARM for Xiaomi Mi 9T. Загрузочный раздел уже форматируется с секторами по 4096 байт. Для Visionox при ручном запуске выбирают дерево устройств davinci-fix-visionox.dtb, для Samsung — davinci-fix.dtb." },
          { type: "note", tone: "warn", text: "Любой push в ветку mainline-arch запускает сборку и заменяет архив в релизе 0.1.0. Пробуйте изменения в своём fork." },
          { type: "p", text: "Пароль пользователя mi9t в своей сборке задаётся секретом ARCH_IMAGE_PASSWORD. В описании опубликованного образа этот пароль не указан." }
        ]
      }
    ]
  },
  {
    slug: "faq",
    title: "FAQ",
    description: "Короткие ответы на вопросы, которые уже возникали.",
    category: "FAQ",
    order: 9,
    sections: [
      {
        id: "official",
        title: "Это официальная прошивка Xiaomi или Ubuntu?",
        blocks: [
          { type: "p", text: "Нет. Независимый проект. Он не связан с Xiaomi, Canonical, авторами Ubuntu и Arch Linux и не одобрен ими." }
        ]
      },
      {
        id: "password",
        title: "Какой пароль у Ubuntu?",
        blocks: [
          { type: "p", text: "В образе 0.1.0 пользователь ubuntu, пароль 123123123. Рабочий стол открывается без него. sudo и SSH — нет." }
        ]
      },
      {
        id: "arch-password",
        title: "А пароль Arch?",
        blocks: [
          { type: "p", text: "Рабочий стол открывается сам, как mi9t. Пароль опубликованного образа не указан. Сервера SSH в образе нет." }
        ]
      },
      {
        id: "screen",
        title: "Почему нельзя гасить экран Ubuntu?",
        blocks: [
          { type: "p", text: "В 0.1.0 после выключения экрана система может перестать отвечать. Пока это не исправлено, экран лучше не гасить. Команды есть в статье про установку Ubuntu." }
        ]
      },
      {
        id: "installer",
        title: "Старый установщик Ubuntu больше не скачивается",
        blocks: [
          { type: "p", text: "Репозиторий ubuntu-davinci-install удалён. Обе системы ставит DavinciHUB Installer 2.0.0." }
        ]
      }
    ]
  }
];

export function getArticle(slug: string): Article | undefined {
  return articles.find((article) => article.slug === slug);
}

export function articleText(article: Article): string {
  return [
    article.title,
    article.description,
    ...article.sections.flatMap((section) => [
      section.title,
      ...section.blocks.flatMap((block) => {
        if (block.type === "p" || block.type === "note" || block.type === "code") return [block.text ?? block.code ?? ""];
        if (block.type === "ul") return block.items;
        return block.rows.flat();
      })
    ])
  ].join(" ").toLowerCase();
}
