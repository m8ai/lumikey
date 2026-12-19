using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Lumikey.Core.Lighting;
using Lumikey.Core.Models;

namespace Lumikey.App.Controls;

/// <summary>
/// Zeichnet eine Tastatur mit den Farben eines Profils (live animiert).
/// Ein Klick auf eine Taste setzt <see cref="SelectedKey"/>.
/// </summary>
public sealed class KeyboardPreview : FrameworkElement
{
    public static readonly DependencyProperty ProfileProperty = DependencyProperty.Register(
        nameof(Profile), typeof(RgbProfile), typeof(KeyboardPreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedKeyProperty = DependencyProperty.Register(
        nameof(SelectedKey), typeof(string), typeof(KeyboardPreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private static readonly KeyboardLayout Layout = KeyboardLayout.GermanTkl;
    private static readonly IReadOnlyList<LampContext> Lamps = Layout.ToLampContexts();
    private static readonly Brush CaseBrush = Freeze(new SolidColorBrush(Color.FromRgb(24, 26, 32)));
    private static readonly Pen KeyPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(60, 64, 76)), 1));
    private static readonly Pen SelectedPen = Freeze(new Pen(Brushes.White, 2.5));
    private static readonly Pen OverridePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(255, 215, 0)), 1.5));
    private static readonly Typeface LabelFace = new("Segoe UI");

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _lastFrame;

    public KeyboardPreview()
    {
        Loaded += (_, _) => CompositionTarget.Rendering += OnRendering;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnRendering;
        Cursor = Cursors.Hand;
        ToolTip = "Auf eine Taste klicken, um ihr eine eigene Farbe zu geben.";
    }

    public RgbProfile? Profile
    {
        get => (RgbProfile?)GetValue(ProfileProperty);
        set => SetValue(ProfileProperty, value);
    }

    public string? SelectedKey
    {
        get => (string?)GetValue(SelectedKeyProperty);
        set => SetValue(SelectedKeyProperty, value);
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        // ~30 Bilder pro Sekunde genügen für die Vorschau.
        if (_clock.Elapsed - _lastFrame < TimeSpan.FromMilliseconds(33))
        {
            return;
        }

        _lastFrame = _clock.Elapsed;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 800 : availableSize.Width;
        return new Size(width, width * (Layout.Height + 0.5) / (Layout.Width + 0.5));
    }

    private (double Unit, double OffsetX, double OffsetY) Geometry()
    {
        const double padding = 0.25;
        var unit = Math.Min(ActualWidth / (Layout.Width + 2 * padding), ActualHeight / (Layout.Height + 2 * padding));
        var offsetX = (ActualWidth - Layout.Width * unit) / 2;
        var offsetY = (ActualHeight - Layout.Height * unit) / 2;
        return (unit, offsetX, offsetY);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var (unit, ox, oy) = Geometry();
        dc.DrawRoundedRectangle(CaseBrush, null, new Rect(0, 0, ActualWidth, ActualHeight), unit * 0.3, unit * 0.3);

        var profile = Profile;
        var time = _clock.Elapsed.TotalSeconds;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var gap = unit * 0.08;

        for (var i = 0; i < Layout.Keys.Count; i++)
        {
            var key = Layout.Keys[i];
            var rect = new Rect(ox + key.X * unit + gap, oy + key.Y * unit + gap, key.Width * unit - 2 * gap, key.Height * unit - 2 * gap);
            var color = profile is null ? RgbColor.Black : EffectEngine.ComputeColor(profile, Lamps[i], time);
            var fill = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
            fill.Freeze();

            var isSelected = string.Equals(SelectedKey, key.Name, StringComparison.OrdinalIgnoreCase);
            var hasOverride = profile?.KeyColors.ContainsKey(key.Name) == true;
            var pen = isSelected ? SelectedPen : hasOverride ? OverridePen : KeyPen;
            dc.DrawRoundedRectangle(fill, pen, rect, unit * 0.12, unit * 0.12);

            var luminance = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
            var text = new FormattedText(key.Label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelFace,
                Math.Max(6, unit * 0.26), luminance > 140 ? Brushes.Black : Brushes.White, dpi)
            {
                MaxTextWidth = Math.Max(1, rect.Width - 4),
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center,
            };
            dc.DrawText(text, new Point(rect.Left + 2, rect.Top + (rect.Height - text.Height) / 2));
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        var (unit, ox, oy) = Geometry();
        var p = e.GetPosition(this);
        var x = (p.X - ox) / unit;
        var y = (p.Y - oy) / unit;
        var hit = Layout.Keys.FirstOrDefault(k => x >= k.X && x <= k.X + k.Width && y >= k.Y && y <= k.Y + k.Height);
        if (hit is not null)
        {
            SelectedKey = hit.Name;
            e.Handled = true;
        }
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
