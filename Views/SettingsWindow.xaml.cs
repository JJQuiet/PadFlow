using System.Windows;

namespace PadFlow;

public partial class SettingsWindow : Window
{
    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        DataContext = settings;
        settings.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(AppSettings.AngleDegrees) or nameof(AppSettings.GlideAngleDegrees))
                Diagram.InvalidateVisual();
        };
        MouseEnter += (_, _) => settings.EditingMap = true;
        MouseLeave += (_, _) => settings.EditingMap = IsMouseCaptureWithin;
        LostMouseCapture += (_, _) => settings.EditingMap = IsMouseOver;
        IsVisibleChanged += (_, _) => settings.EditingMap = IsVisible && IsMouseOver;
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }
}
