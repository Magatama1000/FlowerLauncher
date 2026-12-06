namespace FlowerLauncher.Core.Native;

/// <summary>
/// ウィンドウスタイル・イベント関連のWin32定数。
/// </summary>
internal static class Constants
{
    // GetWindowLong / SetWindowLong の nIndex
    public const int GWL_STYLE = -16;
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TOPMOST = 0x00000008;

    // ウィンドウスタイル (WS_*)
    public const int WS_POPUP = unchecked((int)0x80000000);
    public const int WS_CAPTION = 0x00C00000;
    public const int WS_BORDER = 0x00800000;
    public const int WS_THICKFRAME = 0x00040000;
    public const int WS_SYSMENU = 0x00080000;
    public const int WS_MINIMIZEBOX = 0x00020000;
    public const int WS_MAXIMIZEBOX = 0x00010000;

    // 拡張ウィンドウスタイル (WS_EX_*)
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_TOOLWINDOW = 0x00000080;

    // SetWindowPos フラグ
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const uint SWP_HIDEWINDOW = 0x0080;
    public const uint SWP_FRAMECHANGED = 0x0020; // スタイル変更を即時反映させる

    public static readonly nint HWND_TOPMOST = -1;
    public static readonly nint HWND_NOTOPMOST = -2;
    public static readonly nint HWND_BOTTOM = 1;

    // SetWinEventHook 監視対象イベント
    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    public const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
    public const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;
    public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    public const uint WINEVENT_OUTOFCONTEXT = 0x0000;

    // ChangeDisplaySettingsEx フラグ・戻り値
    public const int CDS_UPDATEREGISTRY = 0x00000001;
    public const int CDS_TEST = 0x00000002;
    public const int DISP_CHANGE_SUCCESSFUL = 0;
    public const int ENUM_CURRENT_SETTINGS = -1;

    public const int DM_PELSWIDTH = 0x00080000;
    public const int DM_PELSHEIGHT = 0x00100000;
    public const int DM_DISPLAYFREQUENCY = 0x00400000;

    // ChangeDisplaySettingsEx 追加の戻り値
    public const int DISP_CHANGE_RESTART = 1;
    public const int DISP_CHANGE_FAILED = -1;
    public const int DISP_CHANGE_BADMODE = -2;

    // ShowWindow コマンド
    public const int SW_MINIMIZE = 6;
    public const int SW_RESTORE = 9;

    // EnumDisplayDevices フラグ
    public const uint EDD_GET_DEVICE_INTERFACE_NAME = 0x00000001;
}

/// <summary>
/// ウィンドウ/フルスクリーンの判定結果。
/// </summary>
public enum WindowMode
{
    Unknown,
    Windowed,
    ExclusiveFullscreen,
}
