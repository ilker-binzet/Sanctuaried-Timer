using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SanctuaryTimers;

internal static class OverlayProbe
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [STAThread]
    public static void Main(string[] args)
    {
        _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Directory.CreateDirectory(args[0]);
        var storage = Directory.CreateTempSubdirectory("sanctuaried-probe-").FullName;
        var now = new DateTimeOffset(2026, 12, 5, 14, 20, 31, TimeSpan.Zero);
        var game = new OverlayRect(-3840, 100, 0, 2260);
        foreach (var (language, density, layout, theme) in new[] {
            ("en","Standard","Obsidian","LayoutDefault"), ("tr","Standard","Obsidian","LayoutDefault"),
            ("tr","Standard","Classic","LayoutDefault"), ("en","Compact","Obsidian","LayoutDefault"),
            ("en","Minimal","Obsidian","LayoutDefault"), ("tr","Standard","Obsidian","Hellfire"),
            ("tr","Standard","Obsidian","Charcoal") })
        {
            var window = (OverlayWindow)Activator.CreateInstance(typeof(OverlayWindow), Members, null, [storage], null)!;
            var type = window.GetType();
            object? Invoke(string method, params object[] parameters) => type.GetMethod(method, Members)!.Invoke(window, parameters);
            object? Field(string name) => type.GetField(name, Members)!.GetValue(window);
            void Set(string name, object value) => type.GetField(name, Members)!.SetValue(window, value);
            object Option(string typeName, string value) => Enum.Parse(type.Assembly.GetType($"SanctuaryTimers.{typeName}")!, value);
            var appearance = type.GetNestedType("Appearance", BindingFlags.NonPublic)!;
            var ctor = appearance.GetConstructors(Members).Single(item => item.GetParameters().Length == 7);
            Set("appearance", ctor.Invoke(new object[] {
                Option("OverlayTheme", theme), 100, false, language == "tr",
                Option("OverlayLayout", layout), Option("OverlayDensity", density), 100
            }));
            Set("regionObservations", new[] { new HelltideObservation(now.AddMinutes(-20).AddSeconds(-31),
                "Kehjistan", now.AddMinutes(34).AddSeconds(29)) });
            Set("worldBoss", new RecurringObservation(now.AddMinutes(9).AddSeconds(29), null, "Wandering Death", "Scosglen"));
            Set("legion", new RecurringObservation(now.AddMinutes(4).AddSeconds(29), null));
            Set("settingsShortcut", "Ctrl+Shift+F9");
            Set("panelShortcut", "Ctrl+Shift+F8");
            Invoke("ApplyLanguage");
            var panel = (Border)Field("PanelFrame")!;
            var hint = (Grid)Field("HintPanel")!;
            var root = (Canvas)Field("SurfaceRoot")!;
            hint.Visibility = Visibility.Visible;
            Set("surface", OverlaySurface.Hint);
            Invoke("PlaceOverlay", game);
            var hintBounds = (OverlayRect)Field("panelBounds")!;
            Check(Math.Abs(hintBounds.Left + hintBounds.Right - game.Left - game.Right) <= 1 &&
                hintBounds.Top == game.Top + game.Height / 9, "Startup notice is centered near the top in a 4K game client");
            var key = (TextBlock)Field("LaunchKey")!;
            Check(key.Text == "Ctrl + Shift + F8" && key.FontSize >= 18, "Startup notice shows the actual registered shortcut at readable size");
            hint.Visibility = Visibility.Collapsed;
            panel.Visibility = Visibility.Visible;
            Set("surface", OverlaySurface.Panel);
            Set("detailsDirty", true);
            Invoke("Draw", now);
            Invoke("PlaceOverlay", game);
            Arrange(root);
            Check(((TextBlock)Field("HelltideTime")!).Text == "34:29", "Helltide time");
            Check(((TextBlock)Field("Forecast")!).Text.Contains("Hawezar"), "Next region");
            Check(((TextBlock)Field("BossTime")!).Text == "09:29", "Boss time");
            Check(((TextBlock)Field("LegionTime")!).Text == "04:29", "Legion time");
            CheckTypeface((TextBlock)Field("HelltideTime")!, "JetBrains Mono");
            CheckTypeface((TextBlock)Field("BossTitle")!, "Plus Jakarta Sans");
            var standard = layout == "Obsidian" && density == "Standard" && theme == "LayoutDefault";
            if (standard)
            {
                CheckTypeface((TextBlock)Field("BrandName")!, "Cinzel");
                Check(((ScaleTransform)Field("ProgressFill")!).ScaleX is > 0.62 and < 0.64, "Helltide remaining fraction");
            }
            string name = standard ? $"overlay-{language}" : $"{layout}-{density}-{theme}";
            WriteImage(root, Path.Combine(args[0], name + ".png"));
            if (standard && language == "tr")
            {
                var settings = (Border)Field("SettingsPanel")!;
                settings.Visibility = Visibility.Visible;
                Set("surface", OverlaySurface.Settings);
                Invoke("PlaceOverlay", game);
                Arrange(root);
                WriteImage(root, Path.Combine(args[0], "settings-tr.png"));
                var button = (Button)Field("MinimalButton")!;
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(panel.Width == 320, "Density selector switches to strip");
            }
            if (standard)
                CheckLauncher(window, language, args[0]);
            window.Close();
        }
        Directory.Delete(storage, recursive: true);
    }

    private static void CheckLauncher(OverlayWindow overlay, string language, string output)
    {
        var open = typeof(OverlayWindow).GetMethod("OpenLauncher", Members)!;
        LauncherWindow Open()
        {
            open.Invoke(overlay, null);
            return Application.Current.Windows.OfType<LauncherWindow>().Single();
        }
        var launcher = Open();
        void Click(string name) => ((Button)launcher.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(launcher.IsVisible && launcher.ShowInTaskbar && ReferenceEquals(launcher, Open()), "One visible launch window");
        var status = (TextBlock)launcher.FindName("StatusText");
        Check(status.Text == (language == "tr" ? "Diablo IV bekleniyor" : "Waiting for Diablo IV"), "Localized idle status");
        launcher.UpdateLayout();
        WriteImage((FrameworkElement)launcher.Content, Path.Combine(output, $"launch-{language}.png"));
        typeof(LauncherWindow).GetMethod("DisplayGame", Members)!.Invoke(launcher, [true]);
        Check(((Button)launcher.FindName("GameButton")).IsVisible, "Game-ready state offers the timer action");
        Click("GameButton");
        Check(launcher.IsVisible && !((Button)launcher.FindName("GameButton")).IsVisible,
            "An exited game leaves the launcher open in waiting state");
        Click("GuideTab");
        Check(((FrameworkElement)launcher.FindName("GuidePage")).IsVisible, "Tray tutorial opens");
        Click("SettingsTab");
        var scale = (ComboBox)launcher.FindName("ScaleChoice");
        scale.SelectedValue = 90;
        Check(((ScaleTransform)overlay.FindName("PanelScale")).ScaleX == 0.9, "Launcher settings update the real overlay");
        Click("TrayButton");
        Check(!launcher.IsVisible, "Minimize dismisses only the launcher");
        launcher = Open();
        Check((int)((ComboBox)launcher.FindName("ScaleChoice")).SelectedValue == 90, "Reopening preserves settings");
        launcher.Close();
    }

    private static void CheckTypeface(TextBlock text, string expected)
    {
        var typeface = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
        Check(typeface.TryGetGlyphTypeface(out var glyph) &&
            glyph.FamilyNames.Values.Any(name => name.StartsWith(expected, StringComparison.Ordinal)),
            $"Packaged {expected} resolves for {text.Name}");
    }

    private static void Arrange(Canvas root)
    {
        var size = new Size(root.Width, root.Height);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
    }

    private static void WriteImage(FrameworkElement element, string path)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth * 2),
            (int)Math.Ceiling(element.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static void Check(bool passed, string description)
    {
        if (!passed)
            throw new InvalidOperationException(description);
        Console.WriteLine(description);
    }
}
