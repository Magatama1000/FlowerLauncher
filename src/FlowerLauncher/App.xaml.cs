using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FlowerLauncher.Core;

namespace FlowerLauncher;

public partial class App : Application
{
    /// <summary>
    /// アプリ全体の未処理例外を捕捉する。ゲームプレイ中にランチャーごと落ちることを避けるため、
    /// 致命的でない例外はログに残した上でアプリを継続させる方針にしている。
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        AppLogger.LogInfo("アプリケーション起動");
    }

    /// <summary>
    /// UIスレッドで発生した未処理例外。e.Handled = true とすることでアプリを継続させる。
    /// </summary>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLogger.LogError("UIスレッドで未処理の例外", e.Exception);

        MessageBox.Show(
            $"予期しないエラーが発生しました。処理を継続しますが、正しく動作しない場合はアプリを再起動してください。\n\n" +
            $"詳細はログファイル(flower-launcher.log)に記録されています。\n\n{e.Exception.Message}",
            "エラーが発生しました",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        e.Handled = true;
    }

    /// <summary>
    /// UIスレッド以外(バックグラウンドスレッド等)で発生した未処理例外。
    /// この種の例外はプロセスの継続を保証できないため、ログに残すのみ。
    /// </summary>
    private static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            AppLogger.LogError("非UIスレッドで未処理の例外", ex);
        }
    }

    /// <summary>
    /// 観測されなかったTaskの例外(async void以外のfire-and-forget等)。
    /// </summary>
    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        AppLogger.LogError("未観測のTask例外", e.Exception);
        e.SetObserved();
    }
}
