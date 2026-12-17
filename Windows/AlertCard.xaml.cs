using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SanctuaryTimers;

internal record AlertText(string Title, string When, string Where, string Route, string Time)
{
    // Match arena names by region, never by a boss carried over from another spawn.
    private static (string? Arena, string? Waypoint) ArenaFor(string? region, bool tr) => region?.ToLowerInvariant() switch
    {
        "fractured peaks" => (tr ? "Hazne" : "The Crucible", "Yelesna"),
        "scosglen" => ("Caen Adar", "Corbach"),
        "dry steppes" => (tr ? "Saraan Kaldera" : "Saraan Caldera", tr ? "Gizli Tepe" : "Hidden Overlook"),
        "kehjistan" => (tr ? "Kurumuş Havza" : "Seared Basin", "Tarsarak"),
        "hawezar" => (tr ? "Hakaret Alanları" : "Fields of Desecration", "Zarbinzet"),
        "nahantu" => (tr ? "Kazan" : "The Cauldron", tr ? "İrin Yamacı" : "Ichorfall"),
        "skovos" => (tr ? "Nefret Havanı" : "Hatred’s Mortar", null),
        _ => default
    };

    internal static string Join(params string?[] parts) => string.Join(" · ", parts.Where(s => !string.IsNullOrWhiteSpace(s)));

    internal static AlertText Format(EventNotice notice, bool tr)
    {
        string T(string key) => UiText.Get(key, tr);
        var rule = notice.Rule;
        var key = (rule.End, rule.Minutes) switch
        {
            (true, 0) => "EndNow", (false, 0) => "StartNow",
            (true, < 0) => "EndsSoon", (false, < 0) => "StartsSoon",
            (true, _) => "EndedAgo", _ => "StartedAgo"
        };
        var when = string.Format(T(key), Math.Abs(rule.Minutes));
        var title = Join(T(rule.Kind.ToString()), notice.Name);
        var region = UiText.Region(notice.Region, tr);
        var (arena, waypoint) = rule.Kind == EventKind.WorldBoss ? ArenaFor(notice.Region, tr) : default;
        var route = waypoint == null ? "" : $"{T("Waypoint")}  ·  {waypoint}";
        if (notice.NextRegion != null)
            route = T("NextPrefix") + Join(UiText.Region(notice.NextRegion, tr), notice.Start.AddHours(1).ToLocalTime().ToString("HH:mm"));
        return new(title, when, Join(region, arena), route, notice.Target.ToLocalTime().ToString("HH:mm"));
    }
}

public partial class AlertCard : UserControl
{
    public AlertCard() => InitializeComponent();

    internal void MarkPreview(string label) => Headline.Text = AlertText.Join(label, Headline.Text);

    internal void Display(EventNotice notice, NotificationOptions settings, OverlayWindow.Appearance appearance, bool animate)
    {
        var text = AlertText.Format(notice, appearance.Turkish);
        var mini = settings.Size == AlertSize.Mini;
        var full = settings.Size == AlertSize.Standard;
        var gothic = settings.Style == AlertStyle.Gothic;
        var palette = OverlayPalette.For(appearance.Theme);
        var kind = notice.Rule.Kind;
        var color = kind switch { EventKind.Helltide => palette.Helltide, EventKind.WorldBoss => palette.Boss, _ => palette.Legion };
        var accent = OverlayWindow.Brush(color);
        Resources["PanelAccent"] = Resources["BossColor"] = Resources["LegionColor"] = accent;
        Glyph.Template = (ControlTemplate)FindResource("Standard" + (kind == EventKind.WorldBoss ? "Boss" : kind.ToString()));
        Width = mini ? 340 : full ? 398 : 370;
        var scale = settings.Scale / 100d;
        LayoutTransform = new ScaleTransform(scale, scale);
        Frame.Background = gothic ? new LinearGradientBrush(OverlayWindow.Brush(palette.High).Color,
            OverlayWindow.Brush(palette.Floor).Color, 85) : OverlayWindow.Brush(palette.Card);
        Frame.BorderBrush = gothic ? OverlayWindow.Brush(color, 160) : OverlayWindow.Brush(palette.Edge);
        Frame.CornerRadius = new CornerRadius(gothic ? 2 : 7);
        Interior.Margin = new Thickness(full ? 16 : 11, mini ? 7 : 12, 12, mini ? 7 : 12);
        Badge.Padding = new Thickness(mini ? 0 : 6);
        Badge.Background = mini ? Brushes.Transparent : OverlayWindow.Brush(color, 26);
        Foreground = OverlayWindow.Brush(palette.Text);
        Place.Foreground = OverlayWindow.Brush(palette.Muted);
        Headline.FontFamily = gothic ? new FontFamily(new Uri("pack://application:,,,/SanctuaryTimers;component/"), "./Assets/Fonts/#Cinzel, Georgia") : FontFamily;
        Headline.FontSize = full ? 16 : 13;
        Headline.Text = mini ? AlertText.Join(notice.Name ?? UiText.Get(kind.ToString(), appearance.Turkish),
            UiText.Region(notice.Region, appearance.Turkish)) : text.Title;
        TimeLabel.Text = text.When;
        TimeLabel.Foreground = Line.Background = accent;
        Place.Text = AlertText.Join(text.Where, text.Time);
        Place.Visibility = mini ? Visibility.Collapsed : Visibility.Visible;
        Route.Text = text.Route;
        Route.Visibility = full && text.Route.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!animate || !SystemParameters.ClientAreaAnimation) return;
        var lifetime = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(settings.Seconds));
        Timeline.SetDesiredFrameRate(lifetime, 10);
        Life.BeginAnimation(ScaleTransform.ScaleXProperty, lifetime);
        var shift = new TranslateTransform();
        RenderTransform = shift;
        var entrance = new DoubleAnimation(-6, 0, TimeSpan.FromMilliseconds(160));
        Timeline.SetDesiredFrameRate(entrance, 20);
        shift.BeginAnimation(TranslateTransform.YProperty, entrance);
        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.Zero));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(160)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromSeconds(settings.Seconds - .25)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromSeconds(settings.Seconds)));
        Timeline.SetDesiredFrameRate(fade, 15);
        BeginAnimation(OpacityProperty, fade);
    }
}
