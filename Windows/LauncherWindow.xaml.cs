using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SanctuaryTimers;

public partial class LauncherWindow : Window
{
    private readonly OverlayWindow overlay;
    private readonly DispatcherTimer gameCheck = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) };
    private bool loadingOptions;
    private bool? gameAvailable;
    private const string Repository = "https://github.com/ilker-binzet/Sanctuaried-Timer";

    internal LauncherWindow(OverlayWindow overlay)
    {
        this.overlay = overlay;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        RefreshPreferences();
        SelectPage(HomePage);
        gameCheck.Tick += (_, _) => RefreshGame();
        Loaded += (_, _) => { RefreshGame(); AnimatePage(); };
        Activated += (_, _) =>
        {
            RefreshPreferences();
            RefreshGame();
            gameCheck.Start();
        };
        Deactivated += (_, _) => gameCheck.Stop();
        Closed += (_, _) => gameCheck.Stop();
    }

    private string T(string key) => UiText.Get(key, overlay.Preferences.Turkish);

    internal void RefreshEventEditor() => EventEditor.Display(overlay.EventChoices, overlay.Preferences.Turkish, overlay.ChangeEvents);

    internal void RefreshPreferences()
    {
        loadingOptions = true;
        try
        {
            foreach (var key in new[] { "Alerts", "About", "Notes", "Report", "Safety", "Notice", "Terms", "ToTray", "Home", "Settings", "TrayGuide", "Running", "StartOverlay", "Shortcuts",
                "ShowHide", "AlternateKeys", "FindTrayIcon", "GuideExpand", "GuideRestore", "Language", "Density",
                "Layout", "Theme", "Scale", "Background" })
                Resources[key] = T(key);
            var prefs = overlay.Preferences;
            RefreshEventEditor();
            var version = typeof(App).Assembly.GetName().Version?.ToString(3);
            VersionTitle.Text = $"Sanctuaried Timer   v{version}";
            Author.Text = $"{T("Developer")}  ·  Ilker Binzet     /     Windows x64";
            if (AlertsPage.IsVisible) AlertsPage.LoadOptions(overlay);
            SetOptions(LanguageChoice, new[] { KeyValuePair.Create(false, "English"), KeyValuePair.Create(true, "Türkçe") }, prefs.Turkish);
            SetEnumOptions(DensityChoice, prefs.Density ?? OverlayDensity.Standard);
            SetEnumOptions(LayoutChoice, prefs.Layout);
            SetEnumOptions(ThemeChoice, prefs.Theme);
            SetPercentOptions(ScaleChoice, 70, 125, prefs.Scale);
            SetPercentOptions(BackgroundChoice, 30, 100, prefs.Background);
            if (gameAvailable.HasValue) DisplayGame(gameAvailable.Value);
        }
        finally { loadingOptions = false; }
    }

    private void SetEnumOptions<TEnum>(ComboBox box, TEnum selected) where TEnum : struct, Enum =>
        SetOptions(box, Enum.GetValues<TEnum>().Select(v => KeyValuePair.Create(v, T(v.ToString()))), selected);

    private static void SetPercentOptions(ComboBox box, int min, int max, int selected) =>
        SetOptions(box, Enumerable.Range(min, max - min + 1).Where(v => v % 5 == 0 || v == selected)
            .Select(v => KeyValuePair.Create(v, $"{v}%")), selected);

    private static void SetOptions<TValue>(ComboBox box, IEnumerable<KeyValuePair<TValue, string>> values, TValue selected)
    {
        box.ItemsSource = values.ToArray();
        box.SelectedValue = selected;
    }

    private void ChangeOption(object sender, SelectionChangedEventArgs e)
    {
        if (loadingOptions || sender is not ComboBox { SelectedValue: { } selected } box) return;
        var prefs = overlay.Preferences;
        var updated = selected switch
        {
            OverlayDensity density => prefs with { Density = density },
            OverlayLayout layout => prefs with { Layout = layout },
            OverlayTheme theme => prefs with { Theme = theme },
            bool turkish => prefs with { Turkish = turkish },
            int scale when box == ScaleChoice => prefs with { Scale = scale },
            int background when box == BackgroundChoice => prefs with { Background = background },
            _ => prefs
        };
        overlay.UpdateAppearance(updated);
    }

    private void RefreshGame()
    {
        var available = NativeWindow.FindGameWindow() != 0;
        if (available != gameAvailable) DisplayGame(available);
    }

    private void DisplayGame(bool available)
    {
        gameAvailable = available;
        StatusText.Text = T(available ? "GameReady" : "GameWaiting");
        StatusHint.Text = T(available ? "ReadyHint" : "WaitHint");
        StatusDot.Fill = available ? Brushes.MediumAquamarine : Brushes.SandyBrown;
        GameButton.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
    }

    private void StartOverlay(object sender, RoutedEventArgs e)
    {
        var game = NativeWindow.FindGameWindow();
        if (game == 0) { DisplayGame(false); return; }
        overlay.OpenPanelInGame(game);
        Close();
    }

    internal void UpdateHistory()
    {
        if (AlertsPage.IsVisible) AlertsPage.RefreshHistory();
    }

    private void OpenAbout(object sender, RoutedEventArgs e) => SelectPage(AboutPage);
    private void OpenAlerts(object sender, RoutedEventArgs e)
    {
        AlertsPage.LoadOptions(overlay);
        SelectPage(AlertsPage);
    }

    private void OpenHomePage(object sender, RoutedEventArgs e) => SelectPage(HomePage);
    private void OpenSettingsPage(object sender, RoutedEventArgs e)
    {
        RefreshPreferences();
        SelectPage(SettingsPage);
    }
    private void OpenGuidePage(object sender, RoutedEventArgs e) => SelectPage(GuidePage);

    private void SelectPage(FrameworkElement current)
    {
        PageScroll.ScrollToTop();
        foreach (var (page, tab) in new (FrameworkElement, Button)[] { (AlertsPage, AlertsTab), (AboutPage, AboutTab), (HomePage, HomeTab), (SettingsPage, SettingsTab), (GuidePage, GuideTab) })
        {
            bool selected = page == current;
            page.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            tab.SetResourceReference(BackgroundProperty, selected ? "SelectedTab" : "IdleTab");
            tab.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }
        if (IsLoaded) AnimatePage();
    }

    private void AnimatePage()
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var duration = TimeSpan.FromMilliseconds(180);
        var enter = new DoubleAnimation(8, 0, duration)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        PageSlide.BeginAnimation(TranslateTransform.YProperty, enter);
        Pages.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1, duration) { FillBehavior = FillBehavior.Stop });
        if (GuidePage.Visibility == Visibility.Visible)
        {
            GuideIcon.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(320)) { FillBehavior = FillBehavior.Stop });
            GuideSlide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-44, 0, TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
            });
        }
    }

    private void MinimizeToTray(object sender, RoutedEventArgs e) => Close();
    private void HandleWindowState(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized) Close();
    }

    private void HandleKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return;
        if (HomePage.Visibility == Visibility.Visible) Close();
        else { SelectPage(HomePage); HomeTab.Focus(); }
        e.Handled = true;
    }

    private void DragTitle(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void OpenRepository(object sender, RoutedEventArgs e)
    {
        var url = (sender as Button)?.Tag switch
        {
            "Terms" => "https://www.blizzard.com/legal",
            "Feeds" => "https://helltides.com/",
            string path => Repository + path,
            _ => Repository
        };
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Win32Exception) { MessageBox.Show(this, url, T("Repository")); }
    }
}
