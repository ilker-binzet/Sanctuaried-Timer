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
        CheckSounds();
        var storage = Directory.CreateTempSubdirectory("sanctuaried-probe-").FullName;
        var now = new DateTimeOffset(2026, 12, 5, 14, 20, 31, TimeSpan.Zero);
        var game = new OverlayRect(-3840, 100, 0, 2260);
        foreach (var (language, density, layout, theme) in new[] {
            ("en","Standard","Obsidian","LayoutDefault"), ("tr","Standard","Obsidian","LayoutDefault"),
            ("tr","Standard","Classic","LayoutDefault"), ("en","Compact","Obsidian","LayoutDefault"),
            ("tr","Compact","Obsidian","LayoutDefault"), ("tr","Minimal","Obsidian","LayoutDefault"),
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
            var slot = new DateTimeOffset(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);
            Set("regionObservations", new[] { new HelltideObservation(slot, "Fractured Peaks", slot.AddMinutes(55)),
                new HelltideObservation(slot.AddHours(1), "Dry Steppes") });
            Set("worldBoss", new RecurringObservation(now.AddMinutes(9).AddSeconds(29), null, "Wandering Death", "Dry Steppes"));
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
            Check(((TextBlock)Field("BossTime")!).Text == "09:29", "Boss time");
            Check(((TextBlock)Field("LegionTime")!).Text == "04:29", "Legion time");
            CheckTypeface((TextBlock)Field("HelltideTime")!, "Inter");
            CheckTypeface((TextBlock)Field("BossTitle")!, "Plus Jakarta Sans");
            var standard = layout == "Obsidian" && density == "Standard" && theme == "LayoutDefault";
            if (standard)
            {
                CheckTypeface((TextBlock)Field("BrandName")!, "Cinzel");
                Check(((EventProgress)Field("HelltideProgress")!).Fraction is > 0.36 and < 0.38, "Helltide elapsed fraction");
                Check(((EventProgress)Field("BossProgress")!).Fraction is > 0.95 and < 0.96, "World Boss elapsed fraction");
                Check(((EventProgress)Field("LegionProgress")!).Fraction is > 0.81 and < 0.83, "Legion elapsed fraction");
            }
            string name = standard ? $"overlay-{language}" : $"{layout}-{density}-{theme}";
            WriteImage(root, Path.Combine(args[0], name + ".png"));
            var fractured = language == "tr" ? "Kırık Tepeler" : "Fractured Peaks";
            var steppes = language == "tr" ? "Kurak Bozkırlar" : "Dry Steppes";
            Check(((TextBlock)Field(density == "Standard" ? "HelltideRegion" : "HelltideTitle")!).Text.Contains(fractured),
                "Localized current region");
            Check(((TextBlock)Field("Forecast")!).Text.Contains(steppes) &&
                ((TextBlock)Field(density == "Minimal" ? "BossTitle" : "BossDetail")!).Text.Contains(steppes),
                "Localized next Helltide and World Boss regions");
            if (standard)
            {
                Set("surface", OverlaySurface.Settings);
                var settings = (Border)Field("SettingsPanel")!;
                settings.Visibility = Visibility.Visible;
                var toggle = (Button)Field("AlertSwitch")!;
                void Switch() => toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check((string)toggle.Content == (language == "tr" ? "Bildirimler" : "Notifications"), "In-game notifications shortcut");
                Switch();
                Invoke("PlaceOverlay", game);
                Arrange(root);
                var host = (ContentControl)Field("AlertsHost")!;
                var editor = (NotificationEditor)host.Content;
                Check(host.Visibility == Visibility.Visible && editor.ActualWidth > 400, "In-game notifications page opens");
                Check((string)toggle.Content == (language == "tr" ? "Geri" : "Back"), "Notifications back button");
                Check(((ComboBox)editor.FindName("SampleKind")).Items.Count == 4, "Four distinct sound previews");
                WriteImage(settings, Path.Combine(args[0], $"in-game-alerts-{language}.png"));
                var sounds = (CheckBox)editor.FindName("Sounds");
                sounds.IsChecked = true;
                sounds.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ((Slider)editor.FindName("Volume")).Value = 35;
                Check((int)((Slider)editor.FindName("Volume")).Value == 35, "In-game sound volume");
                sounds.IsChecked = false;
                sounds.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ((Button)editor.FindName("TestButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(Field("popup") is Window { IsVisible: true, ShowActivated: false }, "Preview works without a launcher");
                Invoke("CloseCard");
                Switch();
                Check(host.Visibility == Visibility.Collapsed && ((FrameworkElement)Field("GeneralSettings")!).Visibility == Visibility.Visible,
                    "Return to in-game timer settings");
            }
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
                CheckLauncher(window, language, args[0], storage);
            window.Close();
        }
        Directory.Delete(storage, recursive: true);
    }

    private static void CheckLauncher(OverlayWindow overlay, string language, string output, string storage)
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
        Click("AboutTab");
        launcher.UpdateLayout();
        Check(((TextBlock)launcher.FindName("Author")).Text.Contains("Ilker Binzet"), "Author credit");
        WriteImage((FrameworkElement)launcher.Content, Path.Combine(output, $"about-{language}.png"));
        Click("AlertsTab");
        launcher.UpdateLayout();
        var alerts = (NotificationEditor)launcher.FindName("AlertsPage");
        Check(alerts.IsVisible && ((CheckBox)alerts.FindName("EnabledBox")).IsChecked == false, "Alerts default off");
        Check(((Slider)alerts.FindName("Volume")).Value == 35, "Launcher and overlay share notification settings");
        var sample = (AlertCard)alerts.FindName("Sample");
        var size = (ComboBox)alerts.FindName("SizeBox");
        var style = (ComboBox)alerts.FindName("StyleBox");
        foreach (var design in Enum.GetValues<AlertStyle>())
        foreach (var density in Enum.GetValues<AlertSize>())
        {
            size.SelectedIndex = (int)density;
            style.SelectedIndex = (int)design;
            launcher.UpdateLayout();
            Check(sample.ActualWidth > 0 && sample.ActualHeight > 0, "Card visible");
            if (density == AlertSize.Standard)
                Check(((TextBlock)sample.FindName("Route")).Text.Contains("Yelesna"), "Arena waypoint");
            WriteImage(sample, Path.Combine(output, $"card-{design}-{density}-{language}.png"));
        }
        WriteImage((FrameworkElement)launcher.Content, Path.Combine(output, $"alerts-{language}.png"));
        ((Button)alerts.FindName("TestButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var popup = (Window)typeof(OverlayWindow).GetField("popup", Members)!.GetValue(overlay)!;
        Check(popup.IsVisible && !popup.ShowActivated && !popup.IsHitTestVisible, "Non-activating preview");
        var group = (Expander)((Border)((StackPanel)alerts.FindName("Groups")).Children[0]).Child;
        group.IsExpanded = true;
        var panel = (StackPanel)group.Content;
        var ruleRows = (StackPanel)panel.Children[0];
        var count = ruleRows.Children.Count;
        var entry = (StackPanel)panel.Children[1];
        ((ComboBox)entry.Children[1]).Text = "17";
        ((Button)entry.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(ruleRows.Children.Count == count + 1, "Custom reminder added");
        ((Button)entry.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(ruleRows.Children.Count == count + 1, "Duplicate suppressed");
        ((Button)((DockPanel)ruleRows.Children[count]).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(ruleRows.Children.Count == count, "Custom reminder removed");
        Click("SettingsTab");
        launcher.UpdateLayout();
        WriteImage((FrameworkElement)launcher.Content, Path.Combine(output, $"launch-settings-{language}.png"));
        var scale = (ComboBox)launcher.FindName("ScaleChoice");
        scale.SelectedValue = 90;
        Check(((ScaleTransform)overlay.FindName("PanelScale")).ScaleX == 0.9, "Launcher settings update the real overlay");
        launcher.UpdateLayout();
        var editor = (EventRowsEditor)launcher.FindName("EventEditor");
        var rows = (ItemsControl)editor.FindName("Rows");
        void Select(int index, string control, bool? visible = null)
        {
            launcher.UpdateLayout();
            var row = (ContentPresenter)rows.ItemContainerGenerator.ContainerFromIndex(index);
            var button = (System.Windows.Controls.Primitives.ButtonBase)row.ContentTemplate.FindName(control, row);
            if (button is CheckBox box) box.IsChecked = visible;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        Select(2, "Pin");
        var container = (StackPanel)overlay.FindName("EventRows");
        Check(container.Children[0] == overlay.FindName("LegionRow"), "Pinned Legion moves to top");
        Select(1, "VisibleChoice", false);
        Select(2, "VisibleChoice", false);
        Check(container.Children.Cast<FrameworkElement>().Count(r => r.Visibility == Visibility.Visible) == 1,
            "Only the selected event occupies layout space");
        var restored = (OverlayWindow)Activator.CreateInstance(typeof(OverlayWindow), Members, null, [storage], null)!;
        var restoredRows = (StackPanel)restored.FindName("EventRows");
        Check(restoredRows.Children[0] == restored.FindName("LegionRow") &&
            restoredRows.Children.Cast<FrameworkElement>().Count(r => r.Visibility == Visibility.Visible) == 1,
            "Visibility, order and pin survive restarting the overlay");
        restored.Close();
        typeof(OverlayWindow).GetMethod("ChangeEvents", Members)!.Invoke(overlay, [TrackedEvents.Restore(null)]);
        Click("TrayButton");
        Check(!launcher.IsVisible, "Minimize dismisses only the launcher");
        launcher = Open();
        Check((int)((ComboBox)launcher.FindName("ScaleChoice")).SelectedValue == 90, "Reopening preserves settings");
        launcher.Close();
    }

    private static void CheckSounds()
    {
        var sound = typeof(OverlayWindow).Assembly.GetType("SanctuaryTimers.EventSound")!;
        var open = sound.GetMethod("Open", BindingFlags.Static | BindingFlags.NonPublic)!;
        var hashes = new System.Collections.Generic.HashSet<string>();
        foreach (var rule in new Reminder[] { new(EventKind.Helltide, false, 0), new(EventKind.Helltide, true, 0),
            new(EventKind.WorldBoss, false, -5), new(EventKind.Legion, false, -2) })
        {
            using var stream = (MemoryStream)open.Invoke(null, [rule, 60])!;
            var clip = stream.ToArray();
            var duration = (clip.Length - 44) / (double)BitConverter.ToInt32(clip, 28);
            Check(duration is >= 1 and <= 2, "Alert duration");
            Check(hashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(clip))), "Distinct clip");
            using var silent = (MemoryStream)open.Invoke(null, [rule, 0])!;
            Check(silent.ToArray().Skip(44).All(value => value == 0), "Muted clip");
        }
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
