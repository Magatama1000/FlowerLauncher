using FlowerLauncher.Core.Models;
using FlowerLauncher.Core;
using MaterialSkin;
using MaterialSkin.Controls;

namespace FlowerLauncher.Forms;

/// <summary>
/// メイン画面。
/// タイトル一覧・起動モード選択・ディスプレイ選択・起動ボタンを配置する。
/// 具体的なコントロール配置(MaterialSkin.2コンポーネント)は次のステップで実装する。
/// </summary>
public partial class MainForm : MaterialForm
{
    private readonly SettingsStore _settingsStore = new();
    private LauncherSettings _settings = new();
    private readonly MaterialSkinManager _materialSkinManager;

    public MainForm()
    {
        InitializeComponent();

        // MaterialSkin.2 テーマ初期化
        // アクセントカラーは要件定義書のパレット(ワインレッド系)に後で合わせて調整する
        _materialSkinManager = MaterialSkinManager.Instance;
        _materialSkinManager.AddFormToManage(this);
        _materialSkinManager.Theme = MaterialSkinManager.Themes.LIGHT;
        _materialSkinManager.ColorScheme = new ColorScheme(
            Primary.Pink800, Primary.Pink900, Primary.Pink500,
            Accent.Pink200, TextShade.WHITE);

        LoadSettings();
    }

    private void LoadSettings()
    {
        _settings = _settingsStore.Load();

        // TODO: タイトル一覧をリストコントロールへ反映
        // TODO: launcherSettings.mode / displayIndex をラジオボタン・コンボボックスへ反映
    }

    // TODO: ＋追加 クリック時の処理(OpenFileDialog → タイトル入力ダイアログ)
    // TODO: ✎編集 クリック時の処理(TitleEditForm を開く)
    // TODO: 起動 クリック時の処理(対象exe起動 + WindowMonitor 開始)
    // TODO: モード切替(ウィンドウ/ボーダーレス)ラジオボタンの CheckedChanged
}
