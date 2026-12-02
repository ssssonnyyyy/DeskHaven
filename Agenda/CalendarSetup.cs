using System;
using System.Linq;
using DeskHaven.Fences;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DeskHaven.Agenda;

/// <summary>Small dialog where the user pastes the calendar addresses, one per line.</summary>
internal sealed class CalendarSetup : Window
{
    static CalendarSetup? _open;

    public static void Open()
    {
        if (_open != null) { _open.Activate(); return; }
        _open = new CalendarSetup();
        _open.Closed += (_, _) => _open = null;
        _open.Show();
        _open.Activate();
    }

    CalendarSetup()
    {
        Title = L.T("DeskHaven – Kalender einrichten");
        Width = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
        Foreground = new SolidColorBrush(Color.FromRgb(0xED, 0xED, 0xED));
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;

        var panel = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };
        panel.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = L.T("Google Kalender: im Browser auf calendar.google.com → Einstellungen → links deinen Kalender wählen → „Kalender integrieren“ → „Privatadresse im iCal-Format“ kopieren und hier einfügen. Mehrere Kalender: eine Adresse pro Zeile."),
        });
        panel.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 10),
            Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A)),
            Text = L.T("Die Adresse ist wie ein Passwort. Sie wird verschlüsselt nur auf diesem PC gespeichert. DeskHaven liest den Kalender nur und ändert nichts."),
        });
        var box = new TextBox
        {
            AcceptsReturn = true,
            Height = 90,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Text = string.Join(Environment.NewLine, CalendarService.Addresses),
        };
        panel.Children.Add(box);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var save = new Button { Content = L.T("Speichern"), IsDefault = true, MinWidth = 90, Padding = new Thickness(14, 6, 14, 6) };
        var cancel = new Button { Content = L.T("Abbrechen"), IsCancel = true, MinWidth = 90, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(8, 0, 0, 0) };
        save.Click += (_, _) =>
        {
            var lines = box.Text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var addresses = lines.Select(CalendarService.Normalize).ToList();
            if (addresses.Any(a => a == null))
            {
                MessageBox.Show(this, L.T("Jede Zeile muss eine Adresse sein, die mit https:// oder webcal:// beginnt."), "DeskHaven");
                return;
            }
            try { CalendarService.SetAddresses(addresses.Select(a => a!).Distinct().ToList()); }
            catch (Exception ex)
            {
                Log.Error(ex);
                MessageBox.Show(this, ex.Message, "DeskHaven");
                return;
            }
            Close();
        };
        cancel.Click += (_, _) => Close();
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        Content = panel;
    }
}
