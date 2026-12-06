using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SanctuaryTimers;

public partial class EventRowsEditor : UserControl
{
    private EventRowOption[] options = [];
    private Action<EventRowOption[]>? changed;
    public EventRowsEditor() => InitializeComponent();

    internal void Display(EventRowOption[] value, bool turkish, Action<EventRowOption[]> onChange)
    {
        options = value;
        changed = onChange;
        string T(string key) => UiText.Get(key, turkish);
        Heading.Text = T("TrackedEvents");
        Hint.Text = T("TrackedEventsHint");
        var count = options.Count(r => r.Visible);
        Rows.ItemsSource = options.Select((r, i) => new Entry(r.Kind, T(r.Kind.ToString()), r.Visible, !r.Visible || count > 1,
            T(r.Pinned ? "UnpinEvent" : "PinEvent"), TrackedEvents.CanMove(options, i, -1), TrackedEvents.CanMove(options, i, 1),
            T("MoveUp") + " · " + T(r.Kind.ToString()), T("MoveDown") + " · " + T(r.Kind.ToString()))).ToArray();
    }

    private static EventKind Kind(object sender) => ((Entry)((FrameworkElement)sender).DataContext).Kind;

    private void ChooseVisibility(object sender, RoutedEventArgs e) =>
        changed?.Invoke(TrackedEvents.SetVisible(options, Kind(sender), ((CheckBox)sender).IsChecked == true));

    private void ChoosePin(object sender, RoutedEventArgs e)
    {
        var row = options.First(r => r.Kind == Kind(sender));
        changed?.Invoke(TrackedEvents.SetPinned(options, row.Kind, !row.Pinned));
    }
    private void MoveUp(object sender, RoutedEventArgs e) => changed?.Invoke(TrackedEvents.Move(options, Kind(sender), -1));
    private void MoveDown(object sender, RoutedEventArgs e) => changed?.Invoke(TrackedEvents.Move(options, Kind(sender), 1));

    private sealed record Entry(EventKind Kind, string Label, bool Visible, bool CanHide, string PinLabel,
        bool Up, bool Down, string UpLabel, string DownLabel);
}
