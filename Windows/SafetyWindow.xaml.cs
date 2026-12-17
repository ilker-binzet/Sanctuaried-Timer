using System;
using System.IO;
using System.Windows;

namespace SanctuaryTimers;

public partial class SafetyWindow : Window
{
    // A change to either localized notice requires fresh consent.
    internal static string Revision => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes(UiText.Get("Notice") + UiText.Get("Notice", true))));
    internal bool Turkish => LanguageBox.SelectedIndex == 1;

    internal SafetyWindow(bool turkish)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        LanguageBox.SelectionChanged += (_, _) =>
        {
            Agree.IsChecked = false;
            Heading.Text = UiText.Get("Safety", Turkish);
            Body.Text = UiText.Get("Notice", Turkish);
            Agree.Content = UiText.Get("AcceptText", Turkish);
            ContinueButton.Content = UiText.Get("ContinueText", Turkish);
            Decline.Content = UiText.Get("Exit", Turkish);
        };
        LanguageBox.SelectedIndex = turkish ? 1 : 0;
    }

    private void Accept(object sender, RoutedEventArgs e)
    {
        if (Agree.IsChecked == true) DialogResult = true;
    }
}
