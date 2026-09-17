namespace FlowerLauncher;

internal static class Program
{
    /// <summary>
    /// アプリケーションのメイン エントリ ポイントです。
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        // MaterialSkin.2 のテーマ設定は MainForm 側(MaterialSkinManager)で行う
        Application.Run(new Forms.MainForm());
    }
}
