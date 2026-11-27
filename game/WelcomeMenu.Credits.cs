using System.Text.RegularExpressions;
using Godot;

namespace FaultlineDemo;

internal sealed partial class WelcomeMenu
{
    private static readonly Regex CreditLink = new(@"\[([^\]]+)\]\(([^)\s]+)\)");
    private VBoxContainer credits = null!;
    private RichTextLabel creditsText = null!;
    private Button creditsButton = null!, creditView = null!;
    private bool showLicenseNotices;

    private void BuildCreditsPage()
    {
        credits = new VBoxContainer { Name = "Credits", Position = new Vector2(1, 168), Visible = false };
        credits.AddThemeConstantOverride("separation", 10);
        panel.AddChild(credits);
        credits.AddChild(Text("ASSET CREDITS", mono, 17, Quiet));
        var card = new PanelContainer { CustomMinimumSize = new Vector2(884, 428) };
        card.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("#0c1820f7"), BorderColor = new Color("#31464f"),
            BorderWidthLeft = 1, BorderWidthBottom = 1, BorderWidthRight = 1,
            ContentMarginLeft = 20, ContentMarginTop = 14, ContentMarginRight = 17, ContentMarginBottom = 13
        });
        credits.AddChild(card);
        creditsText = new RichTextLabel { Name = "Attributions", FocusMode = FocusModeEnum.All };
        creditsText.AddThemeFontOverride("normal_font", body);
        creditsText.AddThemeFontSizeOverride("normal_font_size", 20);
        creditsText.AddThemeColorOverride("default_color", Ink);
        creditsText.AddThemeStyleboxOverride("focus", new StyleBoxFlat
        {
            BgColor = Colors.Transparent, BorderColor = Accent, BorderWidthLeft = 2, ExpandMarginLeft = 6
        });
        card.AddChild(creditsText);
        creditsText.MetaClicked += link =>
        {
            if (Uri.TryCreate(link.AsString(), UriKind.Absolute, out Uri? address) && address.Scheme == Uri.UriSchemeHttps)
                OS.ShellOpen(address.AbsoluteUri);
        };
        creditsText.GuiInput += ScrollCredits;

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 10);
        credits.AddChild(footer);
        var back = MenuButton("Back", Cancel);
        back.CustomMinimumSize = new Vector2(138, 48);
        footer.AddChild(back);
        creditView = MenuButton("License notices", () =>
        {
            ShowCreditText(!showLicenseNotices);
            creditsText.GrabFocus();
        });
        creditView.CustomMinimumSize = new Vector2(205, 48);
        footer.AddChild(creditView);
        var help = Text("Wheel or ↑ / ↓ to scroll", mono, 15, Quiet);
        help.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        help.HorizontalAlignment = HorizontalAlignment.Right;
        footer.AddChild(help);
        creditsText.FocusNeighborLeft = creditsText.GetPathTo(back);
        creditsText.FocusNeighborRight = creditsText.GetPathTo(creditView);
        back.FocusNeighborTop = back.GetPathTo(creditsText);
        creditView.FocusNeighborTop = creditView.GetPathTo(creditsText);
    }

    private void ShowCredits()
    {
        home.Hide();
        settings.Hide();
        controls.Hide();
        credits.Show();
        ShowCreditText(false);
        PlacePanel();
        if (IsVisibleInTree()) creditsText.GrabFocus();
    }

    private void ShowCreditText(bool notices)
    {
        showLicenseNotices = notices;
        creditView.Text = notices ? "Asset credits" : "License notices";
        creditsText.Clear();
        if (notices)
        {
            AddNotice("Franchi SPAS-12 · MIT", "Breakwater.Notice.Spas12");
            AddNotice("Barlow · SIL Open Font License 1.1", "Breakwater.Notice.Barlow");
            AddNotice("IBM Plex Mono · SIL Open Font License 1.1", "Breakwater.Notice.IBM");
        }
        else
        {
            string document = ReadCreditResource("Breakwater.Credits").Replace("\r\n", "\n");
            foreach (string block in document.Split("\n\n", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (block.StartsWith("# ") || block.StartsWith("> ")) continue;
                if (block.StartsWith("## "))
                {
                    CreditHeading(block[3..]);
                    continue;
                }
                if (block.StartsWith('|'))
                {
                    foreach (string row in block.Split('\n').Skip(2))
                    {
                        string[] cells = row.Trim('|').Split('|', 2, StringSplitOptions.TrimEntries);
                        if (cells.Length != 2) continue;
                        AddCreditInline(cells[1]);
                        creditsText.AddText("\n");
                        creditsText.PushColor(Quiet);
                        creditsText.PushFont(mono);
                        creditsText.PushFontSize(14);
                        creditsText.AddText(cells[0].Replace("`", ""));
                        creditsText.Pop();
                        creditsText.Pop();
                        creditsText.Pop();
                        creditsText.AddText("\n\n");
                    }
                    continue;
                }
                AddCreditInline(block.Replace('\n', ' '));
                creditsText.AddText("\n\n");
            }
        }
        creditsText.ScrollToLine(0);
    }

    private void AddCreditInline(string text)
    {
        text = text.Replace("`", "").Replace("**", "");
        int start = 0;
        foreach (Match link in CreditLink.Matches(text))
        {
            creditsText.AddText(text[start..link.Index]);
            string url = link.Groups[2].Value;
            if (url.StartsWith("https://", StringComparison.Ordinal))
            {
                creditsText.PushMeta(url);
                creditsText.PushColor(Accent);
                creditsText.AddText(link.Groups[1].Value);
                creditsText.Pop();
                creditsText.Pop();
            }
            else creditsText.AddText(link.Groups[1].Value);
            start = link.Index + link.Length;
        }
        creditsText.AddText(text[start..]);
    }

    private void CreditHeading(string title)
    {
        creditsText.PushFontSize(25);
        creditsText.PushColor(Accent);
        creditsText.AddText(title + "\n");
        creditsText.Pop();
        creditsText.Pop();
    }

    private void AddNotice(string title, string resource)
    {
        CreditHeading(title);
        creditsText.PushFont(mono);
        creditsText.PushFontSize(16);
        creditsText.AddText(ReadCreditResource(resource) + "\n\n");
        creditsText.Pop();
        creditsText.Pop();
    }

    private static string ReadCreditResource(string resource)
    {
        using Stream stream = typeof(WelcomeMenu).Assembly.GetManifestResourceStream(resource) ??
            throw new InvalidOperationException($"Missing embedded asset credit file {resource}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void ScrollCredits(InputEvent input)
    {
        float movement = input switch
        {
            InputEventKey { Pressed: true, Keycode: Key.Pagedown } => 316,
            InputEventKey { Pressed: true, Keycode: Key.Pageup } => -316,
            _ when input.IsActionPressed("ui_down", allowEcho: true) => 64,
            _ when input.IsActionPressed("ui_up", allowEcho: true) => -64,
            _ => 0
        };
        if (movement == 0) return;
        creditsText.GetVScrollBar().Value += movement;
        creditsText.AcceptEvent();
    }
}
