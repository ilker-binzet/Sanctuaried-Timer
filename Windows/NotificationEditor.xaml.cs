using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SanctuaryTimers;

public partial class NotificationEditor : UserControl
{
    private OverlayWindow owner = null!;
    private bool loading;
    private bool? language;
    private NotificationOptions? displayed;
    private NotificationOptions Options => owner.Alerts;
    private string T(string key) => UiText.Get(key, owner.Preferences.Turkish);
    private static readonly string[] Actions = ["BeforeStart", "AtStart", "AfterStart", "BeforeEnd", "AtEnd", "AfterEnd"];

    public NotificationEditor()
    {
        InitializeComponent();
        foreach (var box in new[] { ChannelBox, PositionBox, StyleBox, SizeBox, SecondsBox, ScaleBox })
            box.SelectionChanged += (_, _) => Change();
        foreach (var box in new[] { EnabledBox, OutsideBox, Sounds })
            box.Click += (_, _) => Change();
        Volume.ValueChanged += (_, _) =>
        {
            if (!loading && owner != null) owner.SetVolume((int)Volume.Value);
        };
        SampleKind.SelectionChanged += (_, _) => { if (!loading) UpdateSample(); };
    }

    private void Choices<TValue>(ComboBox box, TValue value) where TValue : struct, Enum
    {
        box.ItemsSource = Enum.GetNames<TValue>().Select(T).ToArray();
        box.SelectedIndex = Array.IndexOf(Enum.GetValues<TValue>(), value);
    }

    internal void LoadOptions(OverlayWindow window)
    {
        owner = window;
        if (language == owner.Preferences.Turkish && ReferenceEquals(displayed, Options))
        {
            UpdateSample();
            RefreshHistory();
            return;
        }
        displayed = Options;
        language = owner.Preferences.Turkish;
        loading = true;
        foreach (var key in new[] { "EnableAlerts", "Channel", "Position", "SmartHint", "Outside", "VisualStyle",
            "Duration", "Sound", "TryAlert", "Reminders", "CardHelp", "History" }) Resources[key] = T(key);
        EnabledBox.IsChecked = Options.Enabled;
        OutsideBox.IsChecked = Options.OutsideGame;
        Sounds.IsChecked = Options.Sound;
        Volume.Value = Options.Volume;
        Choices(ChannelBox, Options.Channel);
        Choices(SizeBox, Options.Size);
        Choices(StyleBox, Options.Style);
        Choices(PositionBox, Options.Position);
        var sampleIndex = SampleKind.SelectedIndex;
        SampleKind.ItemsSource = new[] { T("HelltideStartSample"), T("HelltideEndSample"), T("WorldBoss"), T("Legion") };
        SampleKind.SelectedIndex = sampleIndex < 0 ? 2 : sampleIndex;
        SecondsBox.ItemsSource = Enumerable.Range(3, 28).ToArray();
        SecondsBox.SelectedItem = Options.Seconds;
        ScaleBox.ItemsSource = Enumerable.Range(14, 12).Select(i => $"{i * 5}%").ToArray();
        ScaleBox.SelectedIndex = (Options.Scale - 70) / 5;
        Groups.Children.Clear();
        foreach (var kind in Enum.GetValues<EventKind>()) Groups.Children.Add(CreateGroup(kind));
        RefreshHistory();
        loading = false;
        UpdateSample();
    }

    private void Change()
    {
        if (loading || owner == null) return;
        owner.SetAlerts(Options with
        {
            Enabled = EnabledBox.IsChecked == true, OutsideGame = OutsideBox.IsChecked == true,
            Sound = Sounds.IsChecked == true, Volume = (int)Volume.Value,
            Position = (AlertPosition)PositionBox.SelectedIndex, Style = (AlertStyle)StyleBox.SelectedIndex,
            Size = (AlertSize)SizeBox.SelectedIndex, Channel = (AlertChannel)ChannelBox.SelectedIndex,
            Seconds = 3 + SecondsBox.SelectedIndex, Scale = 70 + ScaleBox.SelectedIndex * 5
        });
        UpdateSample();
    }

    private EventNotice Example()
    {
        var kind = SampleKind.SelectedIndex switch
        {
            2 => EventKind.WorldBoss,
            3 => EventKind.Legion,
            _ => EventKind.Helltide
        };
        bool ending = SampleKind.SelectedIndex == 1;
        var target = DateTimeOffset.Now.AddMinutes(5);
        return new EventNotice(new Reminder(kind, ending, -5),
            ending ? target.AddMinutes(-55) : target, target,
            kind == EventKind.WorldBoss ? "Ashava" : null, kind == EventKind.Legion ? null : "Fractured Peaks",
            ending ? "Dry Steppes" : null);
    }

    private void UpdateSample()
    {
        OutsideBox.IsEnabled = Options.Channel != AlertChannel.Overlay;
        Volume.IsEnabled = Options.Sound;
        Sample.Display(Example(), Options, owner.Preferences, false);
    }

    private void Test(object sender, RoutedEventArgs e) => owner.TestNotification(Example(), Window.GetWindow(this));

    private static CheckBox Toggle(string label, bool selected, Action<bool> change)
    {
        var box = new CheckBox { Content = label, IsChecked = selected };
        box.Click += (_, _) => change(box.IsChecked == true);
        return box;
    }

    private FrameworkElement CreateGroup(EventKind kind)
    {
        var panel = new StackPanel { Margin = new Thickness(4, 5, 0, 3) };
        var rows = new StackPanel();
        panel.Children.Add(rows);
        void Refresh()
        {
            rows.Children.Clear();
            foreach (var rule in Options.Rules.Where(r => r.Kind == kind))
            {
                var line = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var remove = new Button { Content = "×", ToolTip = T("RemoveRule"), Padding = new Thickness(9, 2, 9, 2) };
                System.Windows.Automation.AutomationProperties.SetName(remove, T("RemoveRule"));
                DockPanel.SetDock(remove, Dock.Right);
                remove.Click += (_, _) =>
                {
                    owner.SetAlerts(Options with { Rules = Options.Rules.Where(r => !r.Matches(rule)).ToArray() });
                    Refresh();
                };
                line.Children.Add(remove);
                var action = (rule.End ? 3 : 0) + Math.Sign(rule.Minutes) + 1;
                var label = T(Actions[action]);
                if (rule.Minutes != 0) label += "  ·  " + string.Format(T("Minutes"), Math.Abs(rule.Minutes));
                var check = Toggle(label, rule.Enabled, enabled => owner.SetAlerts(Options with
                {
                    Rules = Options.Rules.Select(r => r.Matches(rule)
                        ? r with { Enabled = enabled } : r).ToArray()
                }));
                line.Children.Add(check);
                rows.Children.Add(line);
            }
        }
        Refresh();
        var entry = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
        var timing = new ComboBox { ItemsSource = Actions.Take(kind == EventKind.Helltide ? 6 : 3).Select(T).ToArray(),
            SelectedIndex = 0, Width = 165 };
        var minutes = new ComboBox { IsEditable = true, ItemsSource = new[] { 1, 2, 5, 10, 15, 30, 60 }, Text = "10", Width = 74 };
        timing.SelectionChanged += (_, _) => minutes.IsEnabled = timing.SelectedIndex % 3 != 1;
        var add = new Button { Content = T("AddRule"), Margin = new Thickness(0, 2, 0, 6), Padding = new Thickness(10, 4, 10, 4) };
        var error = new TextBlock { Foreground = Brushes.LightSalmon, TextWrapping = TextWrapping.Wrap };
        add.Click += (_, _) =>
        {
            var direction = timing.SelectedIndex % 3 - 1;
            int value = 0;
            if (direction != 0 && (!int.TryParse(minutes.Text, out value) || value is < 1 or > 1440))
            {
                error.Text = T("RuleError");
                return;
            }
            var rule = new Reminder(kind, timing.SelectedIndex >= 3, value * direction);
            if (Options.Rules.Any(r => r.Matches(rule)))
            {
                error.Text = T("RuleError");
                return;
            }
            error.Text = "";
            owner.SetAlerts(Options with { Rules = [.. Options.Rules, rule] });
            Refresh();
        };
        entry.Children.Add(timing);
        entry.Children.Add(minutes);
        entry.Children.Add(add);
        panel.Children.Add(entry);
        panel.Children.Add(error);
        if (kind == EventKind.Helltide)
        {
            panel.Children.Add(Toggle(T("LastMinute"), Options.LastMinute, on => owner.SetAlerts(Options with { LastMinute = on })));
            panel.Children.Add(Toggle(T("ClosingFlash"), Options.ClosingFlash, on => owner.SetAlerts(Options with { ClosingFlash = on })));
        }
        var group = new Expander { Content = panel, Foreground = Foreground,
            Padding = new Thickness(4), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var enabled = Toggle(T(kind.ToString()), Options.Active.Contains(kind), on =>
        {
            owner.SetAlerts(Options with { Active = on ? [.. Options.Active, kind] : Options.Active.Where(k => k != kind).ToArray() });
        });
        enabled.FontWeight = FontWeights.SemiBold;
        group.Header = enabled;
        return new Border { Child = group, Background = OverlayWindow.Brush("#211B20"), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 0, 5) };
    }

    internal void RefreshHistory()
    {
        Records.Children.Clear();
        if (owner.History.Length == 0) Records.Children.Add(new TextBlock { Text = T("EmptyHistory") });
        foreach (var item in owner.History)
        {
            var msg = AlertText.Format(item, owner.Preferences.Turkish);
            Records.Children.Add(new TextBlock { Text = AlertText.Join(item.Due.ToLocalTime().ToString("dd.MM HH:mm"),
                msg.Title, msg.When, msg.Where), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) });
        }
    }
}
