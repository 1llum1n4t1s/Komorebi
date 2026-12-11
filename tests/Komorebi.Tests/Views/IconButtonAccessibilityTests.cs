using System.Text.RegularExpressions;

namespace Komorebi.Tests.Views;

/// <summary>
/// アイコンだけのボタンのアクセシブル名。Avalonia は ToolTip.Tip を AutomationProperties.Name へ導出せず
/// （ToolTip は HelpText にしかならない）、名前のないボタンは支援技術から無名に見える。
/// ToolTip に文言（DynamicResource）を持つアイコンだけのボタンには、同じ文言の AutomationProperties.Name を要求する。
/// </summary>
public partial class IconButtonAccessibilityTests
{
    [GeneratedRegex(@"<(Button|ToggleButton|RepeatButton|v:ModifierButton)\b")]
    private static partial Regex ButtonOpen();

    [Fact]
    public void IconOnlyButtonsWithResourceToolTip_HaveAutomationName()
    {
        var src = Path.Combine(FindRepositoryRoot(), "src");
        var missing = new List<string>();

        foreach (var file in Directory.EnumerateFiles(src, "*.axaml", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (Match match in ButtonOpen().Matches(text))
            {
                var tag = match.Groups[1].Value;
                var openEnd = FindOpenTagEnd(text, match.Index + match.Length);
                var open = text[match.Index..(openEnd + 1)];
                if (open.EndsWith("/>", StringComparison.Ordinal) ||
                    open.Contains("AutomationProperties.Name", StringComparison.Ordinal) ||
                    open.Contains(" Content=\"", StringComparison.Ordinal))
                    continue;

                var closeAt = text.IndexOf($"</{tag}>", openEnd, StringComparison.Ordinal);
                var body = text[(openEnd + 1)..closeAt];
                var bodyWithoutTip = Regex.Replace(body, @"<ToolTip\.Tip>[\s\S]*?</ToolTip\.Tip>", string.Empty);
                if (Regex.IsMatch(bodyWithoutTip, @"<TextBlock|<Run\b|<AccessText|<Label\b|<ContentPresenter") ||
                    !Regex.IsMatch(bodyWithoutTip, @"<Path\b|<Image\b|<v:\w*Icon|<Viewbox|<Canvas"))
                    continue;

                var hasResourceTip = Regex.IsMatch(open, @"ToolTip\.Tip=""\{DynamicResource ") ||
                    Regex.IsMatch(body, @"<ToolTip\.Tip>[\s\S]*?Text=""\{DynamicResource ");
                if (hasResourceTip)
                {
                    var line = text[..match.Index].Count(c => c == '\n') + 1;
                    missing.Add($"{Path.GetRelativePath(src, file)}:{line}");
                }
            }
        }

        Assert.True(missing.Count == 0, "AutomationProperties.Name がないアイコンボタン: " + string.Join(", ", missing));
    }

    private static int FindOpenTagEnd(string text, int from)
    {
        var quote = '\0';
        for (var i = from; i < text.Length; i++)
        {
            var c = text[i];
            if (quote != '\0')
            {
                if (c == quote)
                    quote = '\0';
            }
            else if (c is '"' or '\'')
            {
                quote = c;
            }
            else if (c == '>')
            {
                return i;
            }
        }

        throw new InvalidOperationException("タグの終端が見つかりません。");
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Komorebi.slnx")))
            dir = dir.Parent;

        return dir?.FullName ?? throw new DirectoryNotFoundException("Komorebi.slnx が見つかりません。");
    }
}
