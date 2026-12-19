using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Lumikey.Core.Models;

namespace Lumikey.App.Controls;

/// <summary>Einfache Farbauswahl: Vorschau, Hex-Eingabe, R/G/B-Regler und Schnellfarben.</summary>
public partial class ColorPicker : UserControl
{
    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color), typeof(RgbColor), typeof(ColorPicker),
        new FrameworkPropertyMetadata(RgbColor.White, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((ColorPicker)d).UpdateControls()));

    private static readonly (string Name, RgbColor Color)[] Presets =
    [
        ("Rot", new(255, 0, 0)), ("Orange", new(255, 120, 0)), ("Gelb", new(255, 220, 0)),
        ("Grün", new(0, 220, 60)), ("Türkis", new(0, 220, 200)), ("Blau", new(0, 90, 255)),
        ("Violett", new(150, 0, 255)), ("Pink", new(255, 0, 150)), ("Weiß", new(255, 255, 255)),
        ("Aus (schwarz)", new(0, 0, 0)),
    ];

    private bool _updating;

    public ColorPicker()
    {
        InitializeComponent();
        foreach (var (name, color) in Presets)
        {
            var button = new Button
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(0, 0, 4, 4),
                ToolTip = name,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(color.R, color.G, color.B)),
                BorderBrush = Brushes.Gray,
                Cursor = Cursors.Hand,
                Template = SwatchTemplate(),
            };
            button.Click += (_, _) => Color = color;
            Palette.Children.Add(button);
        }

        UpdateControls();
    }

    public RgbColor Color
    {
        get => (RgbColor)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    private void UpdateControls()
    {
        _updating = true;
        try
        {
            var c = Color;
            RSlider.Value = c.R;
            GSlider.Value = c.G;
            BSlider.Value = c.B;
            if (!HexBox.IsKeyboardFocusWithin)
            {
                HexBox.Text = c.ToHex();
            }

            Swatch.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(c.R, c.G, c.B));
        }
        finally
        {
            _updating = false;
        }
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating || RSlider is null || GSlider is null || BSlider is null)
        {
            return;
        }

        Color = new RgbColor((byte)RSlider.Value, (byte)GSlider.Value, (byte)BSlider.Value);
        HexBox.Text = Color.ToHex();
    }

    private void CommitHex()
    {
        if (RgbColor.TryParse(HexBox.Text, out var color))
        {
            Color = color;
            HexBox.Text = color.ToHex();
        }
        else
        {
            HexBox.Text = Color.ToHex();
        }
    }

    private void HexBox_LostFocus(object sender, RoutedEventArgs e) => CommitHex();

    private void HexBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitHex();
            e.Handled = true;
        }
    }

    private static ControlTemplate SwatchTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
        {
            RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent,
        });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
        {
            RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent,
        });
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }
}
