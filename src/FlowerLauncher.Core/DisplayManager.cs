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
    /// </summary>
    public List<DisplayInfo> GetDisplays()
    {
        var result = new List<DisplayInfo>();
        uint index = 0;

        while (true)
        {
            var device = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (!User32.EnumDisplayDevices(null, index, ref device, 0))
            {
                break; // 列挙終了
            }

            if ((device.StateFlags & DisplayDeviceStateFlags.AttachedToDesktop) != 0)
            {
                var isPrimary = (device.StateFlags & DisplayDeviceStateFlags.PrimaryDevice) != 0;
                result.Add(new DisplayInfo(result.Count, device.DeviceName, device.DeviceString, isPrimary));
            }

            index++;
        }

        return result;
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
