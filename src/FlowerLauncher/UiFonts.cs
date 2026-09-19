using System.Drawing.Text;

namespace FlowerLauncher;

/// <summary>
/// アプリ全体で使うフォントファミリー名を解決する。
/// Noto Sans JPがインストールされていればそれを使い、なければ
/// Yu Gothic UI → Meiryo UI → システム既定フォント、の順でフォールバックする。
/// </summary>
internal static class UiFonts
{
    private static readonly string[] PreferredFontNames =
    {
        "Noto Sans JP",
        "Yu Gothic UI",
        "Meiryo UI",
    };

    public static string FamilyName { get; } = ResolveFamilyName();

    private static string ResolveFamilyName()
    {
        try
        {
            using var installedFonts = new InstalledFontCollection();
            var installedNames = new HashSet<string>(
                installedFonts.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);

            foreach (var name in PreferredFontNames)
            {
                if (installedNames.Contains(name))
                {
                    return name;
                }
            }
        }
        catch
        {
            // フォント列挙に失敗した場合はシステム既定にフォールバックする
        }

        return SystemFonts.DefaultFont.FontFamily.Name;
    }
}
