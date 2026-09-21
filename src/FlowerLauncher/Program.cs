using Velopack;

namespace FlowerLauncher;

internal static class Program
{
    /// <summary>
    /// アプリケーションのエントリポイント。
    /// VelopackApp.Build().Run() は、WPFのメッセージループ(Application.Run)が始まるより前、
    /// かつできるだけ早いタイミングで呼び出す必要がある(アップデート適用直後の再起動時に
    /// 一瞬だけ起動して終了する、といった内部的な処理を担うため)。
    /// そのため、App.xamlの既定のエントリポイント自動生成(ApplicationDefinition)を無効化し、
    /// ここで明示的にWPFアプリケーションを起動している(FlowerLauncher.csproj参照)。
    /// </summary>
    [STAThread]
    private static void Main(string[] args)
    {
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
