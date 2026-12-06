using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SanctuaryTimers;

public partial class OverlayWindow
{
    private OverlayDensity Density => appearance.Density ?? OverlayDensity.Standard;
    private bool ClassicRows => appearance.Layout == OverlayLayout.Classic && Density != OverlayDensity.Minimal;
    private bool ThemeHeader => !ClassicRows && Density == OverlayDensity.Standard && appearance.Theme != OverlayTheme.LayoutDefault;
    private bool Featured => !ClassicRows && !ThemeHeader && Density == OverlayDensity.Standard;

    private static Visibility VisibleIf(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
    private System.Windows.Media.Brush ColorResource(string key) => (System.Windows.Media.Brush)Resources[key];

    private void ApplyAppearance()
    {
        var palette = OverlayPalette.For(appearance.Theme);
        var alpha = (byte)Math.Round(255 * appearance.Background / 100.0);
        Resources["PanelSurface"] = Brush(palette.Surface, alpha);
        Resources["PanelLow"] = Brush(palette.Low, alpha);
        Resources["PanelFloor"] = Brush(palette.Floor);
        Resources["PanelCard"] = Brush(palette.Card, alpha);
        Resources["PanelRaised"] = Brush(palette.Raised);
        Resources["PanelHeaderSurface"] = Brush(palette.High);
        Resources["PanelText"] = Brush(palette.Text);
        Resources["PanelMuted"] = Brush(palette.Muted);
        Resources["PanelEdge"] = Brush(palette.Edge);
        Resources["PanelOutline"] = Brush(palette.Outline);
        Resources["PanelAccent"] = Brush(palette.Helltide);
        Resources["BossColor"] = Brush(palette.Boss);
        Resources["LegionColor"] = Brush(palette.Legion);
        Resources["TopEdge"] = Brush(appearance.Theme == OverlayTheme.LayoutDefault ? palette.PrimaryContainer : palette.Helltide);
        Resources["SelectedFill"] = Brush(palette.PrimaryContainer);
        Resources["LiveSurface"] = Brush(palette.LiveSurface);
        Resources["LiveText"] = Brush(palette.LiveText);
        Resources["HintHalo"] = Brush(palette.Helltide, 18);
        Resources["HintGlow"] = Brush(palette.Helltide, 36);
        Resources["HintSurface"] = Brush(palette.Surface);
        ApplyPanelLayout();
        ApplySettings();
        RefreshShortcutLabels();
    }

    private void ApplyPanelLayout()
    {
        var standard = Density == OverlayDensity.Standard;
        var minimal = Density == OverlayDensity.Minimal;
        var compact = Density == OverlayDensity.Compact;
        var cards = !ClassicRows && !minimal;
        var inset = minimal ? 8 : standard ? 16 : 12;
        PanelFrame.Width = minimal ? 320 : compact ? 384 : 512;
        PanelScale.ScaleX = PanelScale.ScaleY = appearance.Scale / 100.0;
        PanelBody.Margin = ClassicRows ? default : new Thickness(inset);
        PanelFrame.CornerRadius = new CornerRadius(minimal ? 6 : 8);
        PanelHeader.Visibility = VisibleIf(!minimal);
        PanelHeader.Padding = ClassicRows ? new Thickness(16, 12, 16, 12) : default;
        PanelHeader.Margin = new Thickness(0, 0, 0, ClassicRows ? 0 : compact ? 8 : 16);
        PanelHeader.BorderThickness = new Thickness(0, 0, 0, ClassicRows ? 1 : 0);
        PanelHeader.Background = ClassicRows ? ColorResource("PanelLow") : null;
        BrandIcon.Width = BrandIcon.Height = standard && !ClassicRows ? 32 : 24;
        BrandName.FontFamily = ClassicRows ? FontFamily : (FontFamily)Resources["Headline"];
        BrandName.FontSize = standard && !ClassicRows ? 18 : 15;
        BrandName.Text = ClassicRows ? T("AppTitle") : "Sanctuaried Timer";
        ThemeBadge.Visibility = VisibleIf(ThemeHeader);
        ThemeName.Text = T(appearance.Theme.ToString());
        GearIcon.Visibility = VisibleIf(!ClassicRows && !ThemeHeader);
        var shortcutBox = !ClassicRows && !ThemeHeader;
        ShortcutFrame.Padding = shortcutBox ? new Thickness(8,4,8,4) : default;
        ShortcutFrame.BorderThickness = new Thickness(shortcutBox ? 1 : 0);
        ShortcutFrame.Background = shortcutBox ? ColorResource("PanelHeaderSurface") : null;
        TopAccent.Visibility = VisibleIf(!ClassicRows);
        PanelFooter.Visibility = VisibleIf(Featured);

        Resources["PanelTitleSize"] = standard ? 15d : 13d;
        Resources["PanelDetailSize"] = standard ? 13d : 12d;
        Resources["PanelClockSize"] = standard ? 26d : 20d;
        HelltideTime.FontSize = standard && !ClassicRows ? 34 : standard ? 26 : 20;
        LiveBadge.Padding = standard ? new Thickness(8,4,8,4) : new Thickness(4,0,4,0);
        HelltideCountdownLabel.Visibility = BossCountdownLabel.Visibility = LegionCountdownLabel.Visibility = VisibleIf(ClassicRows && standard);
        Forecast.Visibility = BossCaption.Visibility = LegionCaption.Visibility = VisibleIf(!minimal);
        var last = EventChoices.Last(r => r.Visible).Kind;
        for (var i = 0; i < EventChoices.Length; i++)
        {
            var choice = EventChoices[i];
            var row = choice.Kind switch { EventKind.Helltide => HelltideRow, EventKind.WorldBoss => BossRow, _ => LegionRow };
            if (EventRows.Children.IndexOf(row) != i)
            {
                EventRows.Children.Remove(row);
                EventRows.Children.Insert(i, row);
            }
            row.Visibility = VisibleIf(choice.Visible);
            var hasNext = choice.Kind != last;
            row.Margin = new Thickness(0, 0, 0, cards && hasNext ? (compact ? 4 : 8) : 0);
            row.BorderThickness = cards ? new Thickness(1) : new Thickness(0, 0, 0, hasNext ? 1 : 0);
        }
        HelltideProgress.Margin = BossProgress.Margin = LegionProgress.Margin = new Thickness(0, standard ? 8 : 3, 0, 0);
        foreach (var (row, iconFrame, icon, name) in new[] {
            (HelltideRow, HelltideIconFrame, HelltideIcon, "Helltide"),
            (BossRow, BossIconFrame, BossIcon, "Boss"), (LegionRow, LegionIconFrame, LegionIcon, "Legion") })
        {
            var isHelltide = row == HelltideRow;
            row.Padding = minimal ? new Thickness(4,8,4,8) : compact ? new Thickness(12,8,12,8)
                : ClassicRows ? new Thickness(16,12,16,12) : new Thickness(16);
            row.CornerRadius = new CornerRadius(cards ? 6 : 0);
            row.Background = isHelltide && !minimal ? ColorResource("PanelCard") : cards ? ColorResource("PanelLow") : null;
            iconFrame.Width = iconFrame.Height = standard ? (ClassicRows ? 36 : 40) : 16;
            iconFrame.VerticalAlignment = isHelltide && standard ? VerticalAlignment.Top : VerticalAlignment.Center;
            iconFrame.Margin = new Thickness(0,0,standard ? 12 : 8,0);
            iconFrame.BorderThickness = new Thickness(standard ? 1 : 0);
            iconFrame.Background = standard ? ColorResource(isHelltide || ThemeHeader ? "PanelRaised" : "PanelHeaderSurface") : null;
            icon.Template = (ControlTemplate)FindResource($"{Density}{name}");
        }
    }

    internal void ChangeEvents(EventRowOption[] choices)
    {
        EventChoices = choices;
        Save("events.json", choices);
        ApplyPanelLayout();
        RefreshEventEditor();
        launcher?.RefreshEventEditor();
        detailsDirty = true;
        FollowGame();
    }

    private void RefreshEventEditor()
    {
        foreach (var feed in feeds)
            feed.Enabled = EventChoices.First(r => r.Kind == feed.Kind).Visible;
        EventEditor.Display(EventChoices, appearance.Turkish, ChangeEvents);
    }

    private void ApplySettings()
    {
        RefreshEventEditor();
        MarkOptions([StandardButton, CompactButton, MinimalButton], Density.ToString());
        MarkOptions([ClassicButton, ObsidianButton], appearance.Layout.ToString());
        MarkOptions([LayoutDefaultButton, CharcoalButton, HellfireButton], appearance.Theme.ToString(), swatch: true);
        DensityHelp.Text = T($"{Density}Help");
        OpacitySlider.Value = appearance.Background;
        OpacityValue.Text = $"{appearance.Background}%";
        ScaleValue.Text = $"{appearance.Scale}%";
        DecreaseScaleButton.IsEnabled = appearance.Scale > 70;
        IncreaseScaleButton.IsEnabled = appearance.Scale < 125;
    }

    private void MarkOptions(Button[] buttons, string selected, bool swatch = false)
    {
        foreach (var button in buttons)
        {
            var active = Equals(button.Tag, selected);
            button.Background = ColorResource(active ? (swatch ? "PanelRaised" : "SelectedFill") : "PanelFloor");
            button.BorderBrush = ColorResource(swatch && active ? "PanelAccent" : "PanelEdge");
            button.BorderThickness = new Thickness(swatch ? 1 : 0);
            button.Foreground = active && !swatch ? Brushes.White : ColorResource(active ? "PanelText" : "PanelMuted");
        }
    }

    private void ChooseDensity(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Density = Enum.Parse<OverlayDensity>((string)((Button)sender).Tag) });

    private void ChooseLayout(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Layout = Enum.Parse<OverlayLayout>((string)((Button)sender).Tag) });

    private void ChooseTheme(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Theme = Enum.Parse<OverlayTheme>((string)((Button)sender).Tag) });

    private void ChangeOpacity(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsLoaded && appearance.Background != (int)e.NewValue)
            UpdateAppearance(appearance with { Background = (int)e.NewValue });
    }
}
