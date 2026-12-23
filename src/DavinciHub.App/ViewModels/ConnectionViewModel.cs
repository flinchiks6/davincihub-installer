using CommunityToolkit.Mvvm.ComponentModel;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.App.ViewModels;

/// <summary>Presents the connection state of the phone.</summary>
public sealed partial class ConnectionViewModel(PlatformAdapter adapter) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Short), nameof(Detail), nameof(IsGood), nameof(IsAttention), nameof(IsIdle), nameof(CanRebootToFastboot), nameof(NeedsTools))]
    private ConnectionState _state = new(ConnectionKind.Searching);

    private bool IsDavinci => State.Product is "davinci";

    public bool IsGood => State.Kind == ConnectionKind.Fastboot && IsDavinci && State.Unlocked == true;
    public bool IsIdle => State.Kind is ConnectionKind.Searching or ConnectionKind.NotConnected;
    public bool IsAttention => !IsGood && !IsIdle;
    public bool CanRebootToFastboot => State.Kind == ConnectionKind.Android;
    public bool NeedsTools => State.Kind == ConnectionKind.ToolsMissing;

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
        ConnectionKind.Fastboot when State.Unlocked != true => Loc.T($"{State.Serial} · загрузчик заблокирован. Разблокируйте его через Mi Unlock.", $"{State.Serial} · the bootloader is locked. Unlock it with Mi Unlock."),
        ConnectionKind.Fastboot => Loc.T($"{State.Serial} · загрузчик разблокирован", $"{State.Serial} · bootloader unlocked"),
        ConnectionKind.FastbootNoPermissions => adapter.NoPermissionsHint,
        ConnectionKind.MultipleDevices => Loc.T("Оставьте только телефон, на который ставите систему.", "Leave only the phone you are installing to."),
        ConnectionKind.Android => Loc.T($"{State.Product ?? State.Serial} · для установки нужен режим Fastboot.", $"{State.Product ?? State.Serial} · installation needs Fastboot mode."),
        ConnectionKind.AndroidUnauthorized => Loc.T("Подтвердите отладку по USB на экране телефона или перейдите в Fastboot кнопками.", "Allow USB debugging on the phone screen, or enter Fastboot with the buttons."),
        ConnectionKind.ToolsMissing => Loc.T("Укажите папку, в которой лежит fastboot.", "Select the directory that contains fastboot."),
        _ => State.Message ?? ""
    };
}
