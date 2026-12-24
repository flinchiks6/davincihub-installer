using CommunityToolkit.Mvvm.ComponentModel;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.App.ViewModels;

/// <summary>Presents the connection state of the phone.</summary>
public sealed partial class ConnectionViewModel(PlatformAdapter adapter) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Short), nameof(Detail), nameof(IsGood), nameof(IsAttention), nameof(IsIdle), nameof(CanRebootToFastboot), nameof(NeedsTools),
        nameof(DeviceName), nameof(DeviceSubtitle), nameof(Model), nameof(Codename), nameof(Architecture), nameof(Serial), nameof(Link), nameof(Mode), nameof(Bootloader),
        nameof(IsUnlocked), nameof(IsLocked), nameof(Readiness), nameof(Hint))]
    private ConnectionState _state = new(ConnectionKind.Searching);

    private bool IsDavinci => State.Product is "davinci";

    public bool IsGood => State.Kind == ConnectionKind.Fastboot && IsDavinci && State.Unlocked == true;
    public bool IsIdle => State.Kind is ConnectionKind.Searching or ConnectionKind.NotConnected;
    public bool IsAttention => !IsGood && !IsIdle;
    public bool CanRebootToFastboot => State.Kind == ConnectionKind.Android;
    public bool NeedsTools => State.Kind == ConnectionKind.ToolsMissing;

    private bool HasPhone => State.Kind is ConnectionKind.Fastboot or ConnectionKind.Android or ConnectionKind.AndroidUnauthorized or ConnectionKind.FastbootNoPermissions;

    /// <summary>The phone this application is made for, unless another one is connected.</summary>
    public string DeviceName => State.Product is not null && !IsDavinci ? Loc.T("Другое устройство", "Another device") : "Xiaomi Mi 9T";
    public string DeviceSubtitle => State.Product ?? "davinci";

    // What was actually read from the connected phone. A dash means that it is unknown, never a guess.
    public string Model => IsDavinci ? "Xiaomi Mi 9T" : State.Product is not null ? Loc.T("Не поддерживается", "Not supported") : Unknown;
    public string Codename => State.Product ?? Unknown;
    public string Architecture => IsDavinci ? "ARM64" : Unknown;
    public string Serial => State.Serial ?? Unknown;
    private static string Unknown => "—";

    public string Link => State.Kind switch
    {
        ConnectionKind.Searching => Loc.T("Поиск…", "Searching…"),
        ConnectionKind.NotConnected => Loc.T("Не подключён", "Not connected"),
        ConnectionKind.ToolsMissing or ConnectionKind.Error => Loc.T("Неизвестно", "Unknown"),
        ConnectionKind.FastbootNoPermissions => Loc.T("USB, нет доступа", "USB, no access"),
        ConnectionKind.MultipleDevices => Loc.T("Несколько устройств", "Several devices"),
        _ => "USB"
    };

    public string Mode => State.Kind switch
    {
        ConnectionKind.Fastboot or ConnectionKind.FastbootNoPermissions => "Fastboot",
        ConnectionKind.Android or ConnectionKind.AndroidUnauthorized => "Android",
        _ => Unknown
    };

    public bool IsUnlocked => State.Unlocked == true;
    public bool IsLocked => State.Unlocked == false;

    public string Bootloader => State.Unlocked switch
    {
        true => Loc.T("Разблокирован", "Unlocked"),
        false => Loc.T("Заблокирован", "Locked"),
        _ when State.Kind == ConnectionKind.Fastboot => Loc.T("Неизвестно", "Unknown"),
        _ => HasPhone ? Loc.T("Виден в Fastboot", "Shown in Fastboot") : Unknown
    };

    public string Readiness => State.Kind switch
    {
        _ when IsGood => Loc.T("Готов к установке", "Ready to install"),
        ConnectionKind.Searching => Loc.T("Поиск телефона", "Looking for a phone"),
        ConnectionKind.NotConnected => Loc.T("Ожидает подключения", "Waiting for a phone"),
        ConnectionKind.Fastboot when !IsDavinci => Loc.T("Не поддерживается", "Not supported"),
        ConnectionKind.Fastboot when IsLocked => Loc.T("Нужна разблокировка", "Unlock required"),
        ConnectionKind.Fastboot => Loc.T("Загрузчик не ответил", "No bootloader answer"),
        ConnectionKind.Android => Loc.T("Нужен Fastboot", "Fastboot required"),
        ConnectionKind.AndroidUnauthorized => Loc.T("Нужно разрешение", "Permission required"),
        ConnectionKind.FastbootNoPermissions => Loc.T("Нет доступа к USB", "No USB access"),
        ConnectionKind.MultipleDevices => Loc.T("Оставьте один телефон", "Leave one phone"),
        ConnectionKind.ToolsMissing => Loc.T("Нужен fastboot", "fastboot required"),
        _ => Loc.T("Ошибка fastboot", "fastboot error")
    };

    public string Short => State.Kind switch
    {
        ConnectionKind.Searching => Loc.T("Поиск телефона…", "Looking for a phone…"),
        ConnectionKind.ToolsMissing => Loc.T("fastboot не найден", "fastboot not found"),
        ConnectionKind.NotConnected => Loc.T("Телефон не подключён", "No phone connected"),
        ConnectionKind.Fastboot => $"Fastboot · {State.Product ?? "?"}",
        ConnectionKind.FastbootNoPermissions => Loc.T("Нет доступа к USB", "No USB access"),
        ConnectionKind.MultipleDevices => Loc.T("Несколько устройств", "Several devices"),
        ConnectionKind.Android => $"Android · {State.Product ?? "?"}",
        ConnectionKind.AndroidUnauthorized => Loc.T("Android · нет разрешения", "Android · not authorised"),
        _ => Loc.T("Ошибка fastboot", "fastboot error")
    };

    /// <summary>One line for the status card: what to do next, or what is connected.</summary>
    public string Hint => IsGood ? Loc.T($"Серийный номер {State.Serial}", $"Serial number {State.Serial}") : Detail.Length > 0 ? Detail : Title;

    public string Title => State.Kind switch
    {
        ConnectionKind.Fastboot when IsDavinci => Loc.T("Xiaomi Mi 9T подключён в Fastboot", "Xiaomi Mi 9T is connected in Fastboot"),
        ConnectionKind.Fastboot => Loc.T("Подключено другое устройство", "A different device is connected"),
        ConnectionKind.Android => Loc.T("Телефон подключён, запущен Android", "The phone is connected and running Android"),
        ConnectionKind.AndroidUnauthorized => Loc.T("Телефон ждёт разрешения отладки", "The phone is waiting for debugging permission"),
        ConnectionKind.MultipleDevices => Loc.T("Подключено несколько устройств", "Several devices are connected"),
        ConnectionKind.FastbootNoPermissions => Loc.T("Нет доступа к USB-устройству", "No access to the USB device"),
        ConnectionKind.ToolsMissing => Loc.T("Android Platform Tools не найдены", "Android Platform Tools were not found"),
        _ => Short
    };

    public string Detail => State.Kind switch
    {
        ConnectionKind.Searching => "",
        ConnectionKind.NotConnected => Loc.T("Выключите телефон, зажмите «Громкость вниз» + «Питание» до надписи FASTBOOT и подключите кабель.",
            "Power the phone off, hold Volume Down + Power until FASTBOOT appears, then connect the cable."),
        ConnectionKind.Fastboot when !IsDavinci => Loc.T($"Определено как «{State.Product ?? "неизвестно"}». Программа работает только с davinci.", $"Identified as \"{State.Product ?? "unknown"}\". This application only works with davinci."),
        ConnectionKind.Fastboot when State.Unlocked is null => Loc.T($"{State.Serial} · телефон не сообщил состояние загрузчика. Подключите кабель заново.", $"{State.Serial} · the phone did not report the bootloader state. Reconnect the cable."),
        ConnectionKind.Fastboot when State.Unlocked == false => Loc.T($"{State.Serial} · загрузчик заблокирован. Разблокируйте его через Mi Unlock.", $"{State.Serial} · the bootloader is locked. Unlock it with Mi Unlock."),
        ConnectionKind.Fastboot => Loc.T($"{State.Serial} · загрузчик разблокирован", $"{State.Serial} · bootloader unlocked"),
        ConnectionKind.FastbootNoPermissions => adapter.NoPermissionsHint,
        ConnectionKind.MultipleDevices => Loc.T("Оставьте только телефон, на который ставите систему.", "Leave only the phone you are installing to."),
        ConnectionKind.Android => Loc.T($"{State.Product ?? State.Serial} · для установки нужен режим Fastboot.", $"{State.Product ?? State.Serial} · installation needs Fastboot mode."),
        ConnectionKind.AndroidUnauthorized => Loc.T("Подтвердите отладку по USB на экране телефона или перейдите в Fastboot кнопками.", "Allow USB debugging on the phone screen, or enter Fastboot with the buttons."),
        ConnectionKind.ToolsMissing => Loc.T("Укажите папку, в которой лежит fastboot.", "Select the directory that contains fastboot."),
        _ => State.Message ?? ""
    };
}
