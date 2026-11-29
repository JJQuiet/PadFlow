using System.Windows;

namespace PadFlow;

public partial class SettingsWindow : Window
{
    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        DataContext = settings;
        ScrollAngle.Text = settings.AngleDegrees.ToString();
        GlideAngle.Text = settings.GlideAngleDegrees.ToString();
        Diagram.SelectionChanged += (_, _) => SelectionLabel.Text = Diagram.Selection;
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

    private void SelectPaint(object sender, RoutedEventArgs e)
    {
        if (Diagram != null && sender is System.Windows.Controls.RadioButton { Tag: string kind })
            Diagram.PaintKind = kind[0];
    }

    private void ApplyPreset(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(ScrollAngle.Text, out int scroll) || scroll is < 0 or > 60 ||
            !int.TryParse(GlideAngle.Text, out int glide) || glide is < 0 or > 25)
        {
            System.Windows.MessageBox.Show("滚动角度填写 0–60°，延长角度填写 0–25°。", "PadFlow");
            return;
        }
        var settings = (AppSettings)DataContext;
        settings.AngleDegrees = scroll;
        settings.GlideAngleDegrees = glide;
        settings.DirectionMap = GestureAngles.DefaultMap(scroll, glide);
        Diagram.InvalidateVisual();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }
}
