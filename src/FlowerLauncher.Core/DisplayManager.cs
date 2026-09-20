using System.Drawing;
using System.Runtime.InteropServices;
using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// UI表示用のディスプレイ情報(コンボボックスの「1 PHL224E5」のような表示に使う)。
/// </summary>
public record DisplayInfo(int Index, string DeviceName, string DeviceString, bool IsPrimary);

/// <summary>
/// ディスプレイの列挙・対応解像度の取得・解像度変更を行う。
/// 対象ディスプレイ1台のみを変更し、他のディスプレイには影響しない
/// (ChangeDisplaySettingsExの第1引数にデバイス名を指定することで実現)。
/// </summary>
public class DisplayManager
{
    /// <summary>
    /// 接続中(デスクトップにアタッチ済み)のディスプレイ一覧を取得する。
    /// UIの「ディスプレイ選択」コンボボックス用。
    ///
    /// EnumDisplayDevices は1段階目(lpDevice=null)だとアダプタ(GPU)単位の列挙になり、
    /// DeviceString がGPU名になってしまう。モニター名を得るには、
    /// アダプタのDeviceName(例: \\.\DISPLAY1)を指定して2段階目を呼ぶ必要がある。
    /// </summary>
    public List<DisplayInfo> GetDisplays()
    {
        var result = new List<DisplayInfo>();
        uint adapterIndex = 0;

        while (true)
        {
            var adapter = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (!User32.EnumDisplayDevices(null, adapterIndex, ref adapter, 0))
            {
                break; // 列挙終了
            }
            adapterIndex++;

            if ((adapter.StateFlags & DisplayDeviceStateFlags.AttachedToDesktop) == 0)
            {
                continue;
            }

            var isPrimary = (adapter.StateFlags & DisplayDeviceStateFlags.PrimaryDevice) != 0;
            var monitorName = GetMonitorFriendlyName(adapter.DeviceName)
                ?? GetMonitorName(adapter.DeviceName)
                ?? adapter.DeviceString;

            result.Add(new DisplayInfo(result.Count, adapter.DeviceName, monitorName, isPrimary));
        }

        return result;
    }

    /// <summary>
    /// CCD API(QueryDisplayConfig等)を使い、Windows設定画面と同じ「モニターの型番」
    /// (例: "PHL224E5")を取得する。EDIDから読み取った正式な名称が得られる。
    /// 取得できない場合はnullを返す(呼び出し側でフォールバックする)。
    /// </summary>
    private static string? GetMonitorFriendlyName(string adapterDeviceName)
    {
        try
        {
            if (DisplayConfigNative.GetDisplayConfigBufferSizes(
                    DisplayConfigNative.QDC_ONLY_ACTIVE_PATHS, out var pathCount, out var modeCount)
                != DisplayConfigNative.ERROR_SUCCESS)
            {
                return null;
            }

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];

            if (DisplayConfigNative.QueryDisplayConfig(
                    DisplayConfigNative.QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, 0)
                != DisplayConfigNative.ERROR_SUCCESS)
            {
                return null;
            }

            for (var i = 0; i < pathCount; i++)
            {
                var path = paths[i];

                // まずこのパスのソース(GDIデバイス名、例: \\.\DISPLAY1)を取得し、
                // 対象アダプタと一致するか確認する
                var sourceName = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
                {
                    Header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        Type = DisplayConfigNative.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                        Size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                        AdapterId = path.SourceInfo.AdapterId,
                        Id = path.SourceInfo.Id,
                    },
                };

                if (DisplayConfigNative.DisplayConfigGetDeviceInfo(ref sourceName) != DisplayConfigNative.ERROR_SUCCESS)
                {
                    continue;
                }

                if (!string.Equals(sourceName.ViewGdiDeviceName, adapterDeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // 一致したら、このパスのターゲット(モニター本体)の名称を取得する
                var targetName = new DISPLAYCONFIG_TARGET_DEVICE_NAME
                {
                    Header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        Type = DisplayConfigNative.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                        Size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                        AdapterId = path.TargetInfo.AdapterId,
                        Id = path.TargetInfo.Id,
                    },
                };

                if (DisplayConfigNative.DisplayConfigGetDeviceInfo(ref targetName) != DisplayConfigNative.ERROR_SUCCESS)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(targetName.MonitorFriendlyDeviceName))
                {
                    return targetName.MonitorFriendlyDeviceName;
                }
            }
        }
        catch
        {
            // CCD APIが使えない/失敗する環境では黙ってフォールバックする
        }

        return null;
    }

    /// <summary>
    /// アダプタに接続されたモニターのDeviceStringを取得する(モニター名)。
    /// 取得できない場合は null を返す(呼び出し側でGPU名等にフォールバックする)。
    /// </summary>
    private static string? GetMonitorName(string adapterDeviceName)
    {
        var monitor = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        if (!User32.EnumDisplayDevices(adapterDeviceName, 0, ref monitor, Constants.EDD_GET_DEVICE_INTERFACE_NAME))
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(monitor.DeviceString) ? null : monitor.DeviceString;
    }

    /// <summary>
    /// 指定デバイスの現在の表示領域(仮想デスクトップ座標)を取得する。
    /// WinFormsのScreenクラスはキャッシュされることがあり解像度変更直後は値が古い場合があるため、
    /// 常にWin32から直接取得する。
    /// </summary>
    public Rectangle GetDeviceBounds(string deviceName)
    {
        var devMode = CreateDevMode();
        if (!User32.EnumDisplaySettings(deviceName, Constants.ENUM_CURRENT_SETTINGS, ref devMode))
        {
            throw new InvalidOperationException($"ディスプレイの位置情報を取得できませんでした: {deviceName}");
        }

        return new Rectangle(devMode.dmPositionX, devMode.dmPositionY, devMode.dmPelsWidth, devMode.dmPelsHeight);
    }

    /// <summary>
    /// 指定デバイス名の対応解像度一覧を取得する(重複を除いた幅x高さxリフレッシュレートの組)。
    /// </summary>
    public List<Resolution> GetAvailableResolutions(string deviceName)
    {
        var resolutions = new List<Resolution>();
        var seen = new HashSet<(int, int, int)>();
        int modeIndex = 0;

        while (true)
        {
            var devMode = CreateDevMode();
            if (!User32.EnumDisplaySettings(deviceName, modeIndex, ref devMode))
            {
                break;
            }

            var key = (devMode.dmPelsWidth, devMode.dmPelsHeight, devMode.dmDisplayFrequency);
            if (seen.Add(key))
            {
                resolutions.Add(new Resolution(devMode.dmPelsWidth, devMode.dmPelsHeight, devMode.dmDisplayFrequency));
            }

            modeIndex++;
        }

        return resolutions;
    }

    /// <summary>
    /// 指定デバイスの現在の解像度を取得する。
    /// </summary>
    public Resolution GetCurrentResolution(string deviceName)
    {
        var devMode = CreateDevMode();
        if (!User32.EnumDisplaySettings(deviceName, Constants.ENUM_CURRENT_SETTINGS, ref devMode))
        {
            throw new InvalidOperationException($"現在のディスプレイ設定を取得できませんでした: {deviceName}");
        }

        return new Resolution(devMode.dmPelsWidth, devMode.dmPelsHeight, devMode.dmDisplayFrequency);
    }

    /// <summary>
    /// 指定デバイスの解像度を変更する。対象ディスプレイのみに適用され、他のディスプレイには影響しない。
    /// レジストリへの永続化は行わない(セッション中のみの一時変更。ゲーム終了時に元へ戻す運用を想定)。
    /// </summary>
    /// <returns>変更に成功した場合 true。</returns>
    public bool ChangeResolution(string deviceName, Resolution resolution)
    {
        var devMode = CreateDevMode();
        if (!User32.EnumDisplaySettings(deviceName, Constants.ENUM_CURRENT_SETTINGS, ref devMode))
        {
            return false;
        }

        devMode.dmPelsWidth = resolution.Width;
        devMode.dmPelsHeight = resolution.Height;
        devMode.dmDisplayFrequency = resolution.RefreshRate;
        devMode.dmFields = Constants.DM_PELSWIDTH | Constants.DM_PELSHEIGHT | Constants.DM_DISPLAYFREQUENCY;

        // dwflags = 0 (CDS_NONE): レジストリに保存せず、動的にディスプレイ設定を変更する
        var result = User32.ChangeDisplaySettingsEx(deviceName, ref devMode, 0, 0, 0);

        return result == Constants.DISP_CHANGE_SUCCESSFUL;
    }

    /// <summary>
    /// 変更した解像度を元に戻す。deviceNameにnullを渡してChangeDisplaySettingsExを呼ぶことで、
    /// レジストリに保存された既定の設定に復帰させる。
    /// </summary>
    public bool RestoreResolution(string deviceName)
    {
        // devModeを渡さず(0参照相当)にリセットする方法がP/Invoke上扱いづらいため、
        // レジストリ上の既定値(ENUM_REGISTRY_SETTINGS)を明示的に取得して適用する。
        const int ENUM_REGISTRY_SETTINGS = -2;

        var devMode = CreateDevMode();
        if (!User32.EnumDisplaySettings(deviceName, ENUM_REGISTRY_SETTINGS, ref devMode))
        {
            return false;
        }

        devMode.dmFields = Constants.DM_PELSWIDTH | Constants.DM_PELSHEIGHT | Constants.DM_DISPLAYFREQUENCY;
        var result = User32.ChangeDisplaySettingsEx(deviceName, ref devMode, 0, 0, 0);

        return result == Constants.DISP_CHANGE_SUCCESSFUL;
    }

    private static DEVMODE CreateDevMode()
    {
        var devMode = new DEVMODE
        {
            dmDeviceName = string.Empty,
            dmFormName = string.Empty,
        };
        devMode.dmSize = (short)Marshal.SizeOf<DEVMODE>();
        return devMode;
    }
}
