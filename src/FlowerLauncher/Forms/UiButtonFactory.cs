namespace FlowerLauncher.Forms;

/// <summary>
/// MaterialSkinのMaterialButtonは、Control.Fontを実際の文字描画に使わず
/// 内部の固定フォントテーブル(日本語グリフのないRoboto系)で描画してしまい、
/// 個別にFontを設定しても反映されないため、標準のButtonをフラットスタイルで
/// 装飾したものをMaterialButtonの代わりに使う。これならFontが確実に反映される。
/// </summary>
internal static class UiButtonFactory
{
    private static readonly Color PrimaryColor = Color.FromArgb(0x7A, 0x1F, 0x4B);
    private static readonly Color PrimaryHoverColor = Color.FromArgb(0x8E, 0x2A, 0x5C);
    private static readonly Color SecondaryColor = Color.FromArgb(0xEE, 0xEE, 0xEE);
    private static readonly Color SecondaryTextColor = Color.FromArgb(0x2B, 0x2B, 0x2B);

    /// <summary>アクセントカラーで塗りつぶした主要アクション用ボタン(起動・保存・追加等)。</summary>
    public static Button CreatePrimary(string text, Point location, int width, int height = 32)
    {
        var button = Create(text, location, width, height);
        button.BackColor = PrimaryColor;
        button.ForeColor = Color.White;
        button.FlatAppearance.MouseOverBackColor = PrimaryHoverColor;
        button.FlatAppearance.MouseDownBackColor = PrimaryHoverColor;
        return button;
    }

    /// <summary>淡色背景の副次アクション用ボタン(編集・キャンセル・削除等)。</summary>
    public static Button CreateSecondary(string text, Point location, int width, int height = 32)
    {
        var button = Create(text, location, width, height);
        button.BackColor = SecondaryColor;
        button.ForeColor = SecondaryTextColor;
        return button;
    }

    private static Button Create(string text, Point location, int width, int height)
    {
        var button = new Button
        {
            Text = text,
            Location = location,
            Width = width,
            Height = height,
            FlatStyle = FlatStyle.Flat,
            Font = new Font(UiFonts.FamilyName, 9f),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }
}
