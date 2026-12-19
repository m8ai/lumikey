using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Lumikey.Core.Lighting;
using Lumikey.Core.Models;

namespace Lumikey.App.Controls;

/// <summary>
/// Zeichnet eine Tastatur mit den Farben eines Profils. Ein Klick auf eine Taste setzt <see cref="SelectedKey"/>.
/// Animierte Effekte werden mit ~30 Bildern pro Sekunde gezeichnet, solange die Vorschau sichtbar ist;
/// statische Profile nur, wenn sich etwas ändert (<see cref="Revision"/>).
/// </summary>
public sealed class KeyboardPreview : FrameworkElement
{
    public static readonly DependencyProperty ProfileProperty = DependencyProperty.Register(
        nameof(Profile), typeof(RgbProfile), typeof(KeyboardPreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnContentChanged));

    /// <summary>Änderungszähler des Profils: Das Profil wird an Ort und Stelle geändert, daher reicht die Referenz nicht.</summary>
    public static readonly DependencyProperty RevisionProperty = DependencyProperty.Register(
        nameof(Revision), typeof(int), typeof(KeyboardPreview),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender, OnContentChanged));

    public static readonly DependencyProperty SelectedKeyProperty = DependencyProperty.Register(
        nameof(SelectedKey), typeof(string), typeof(KeyboardPreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(33);
    private static readonly KeyboardLayout Layout = KeyboardLayout.GermanTkl;
    private static readonly IReadOnlyList<LampContext> Lamps = Layout.ToLampContexts();
    private static readonly Brush CaseBrush = Freeze(new SolidColorBrush(Color.FromRgb(24, 26, 32)));
    private static readonly Pen KeyPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(60, 64, 76)), 1));
    private static readonly Pen SelectedPen = Freeze(new Pen(Brushes.White, 2.5));
    private static readonly Pen OverridePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(255, 215, 0)), 1.5));
    private static readonly Typeface LabelFace = new("Segoe UI");

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly SolidColorBrush?[] _fills = new SolidColorBrush?[Layout.Keys.Count];
    private readonly RgbColor[] _fillColors = new RgbColor[Layout.Keys.Count];

    // Beschriftungen ändern sich nur mit Größe, DPI oder Hell/Dunkel der Taste – sie werden zwischengespeichert.
    private readonly FormattedText?[] _darkLabels = new FormattedText?[Layout.Keys.Count];
    private readonly FormattedText?[] _lightLabels = new FormattedText?[Layout.Keys.Count];
    private double _labelUnit;
    private double _labelDpi;

    private TimeSpan _lastFrame;
    private bool _subscribed;
    private Window? _window;

    public KeyboardPreview()
    {
        Loaded += (_, _) =>
        {
            _window = Window.GetWindow(this);
            if (_window is not null)
            {
                _window.StateChanged += OnWindowStateChanged;
            }

            UpdateAnimation();
        };
        Unloaded += (_, _) =>
        {
            if (_window is not null)
            {
                _window.StateChanged -= OnWindowStateChanged;
                _window = null;
            }

            StopAnimation();
        };
        IsVisibleChanged += (_, _) => UpdateAnimation();
        Cursor = Cursors.Hand;
        ToolTip = "Auf eine Taste klicken, um ihr eine eigene Farbe zu geben.";
    }

    public RgbProfile? Profile
    {
        get => (RgbProfile?)GetValue(ProfileProperty);
        set => SetValue(ProfileProperty, value);
    }

    public int Revision
    {
        get => (int)GetValue(RevisionProperty);
        set => SetValue(RevisionProperty, value);
    }

    public string? SelectedKey
    {
        get => (string?)GetValue(SelectedKeyProperty);
        set => SetValue(SelectedKeyProperty, value);
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => UpdateAnimation();

    private static void OnContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((KeyboardPreview)d).UpdateAnimation();

    /// <summary>Nur animierte und sichtbare Vorschauen hängen am Bildtakt von WPF (nicht bei minimiertem Fenster).</summary>
    private void UpdateAnimation()
    {
        var animate = IsLoaded && IsVisible && _window?.WindowState != WindowState.Minimized
            && Profile is { } profile && EffectEngine.IsAnimated(profile);
        if (animate && !_subscribed)
        {
            CompositionTarget.Rendering += OnRendering;
            _subscribed = true;
        }
        else if (!animate)
        {
            StopAnimation();
        }
    }

    private void StopAnimation()
    {
        if (_subscribed)
        {
            CompositionTarget.Rendering -= OnRendering;
            _subscribed = false;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = _clock.Elapsed;
        if (now - _lastFrame < FrameInterval)
        {
            return;
        }

        _lastFrame = now;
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
        if (unit != _labelUnit || dpi != _labelDpi)
        {
            Array.Clear(_darkLabels);
            Array.Clear(_lightLabels);
            _labelUnit = unit;
            _labelDpi = dpi;
        }

        var gap = unit * 0.08;
        var radius = unit * 0.12;
        var selected = SelectedKey;

        for (var i = 0; i < Layout.Keys.Count; i++)
        {
            var key = Layout.Keys[i];
            var rect = new Rect(ox + key.X * unit + gap, oy + key.Y * unit + gap, key.Width * unit - 2 * gap, key.Height * unit - 2 * gap);
            var color = profile is null ? RgbColor.Black : EffectEngine.ComputeColor(profile, Lamps[i], time);

            var isSelected = string.Equals(selected, key.Name, StringComparison.OrdinalIgnoreCase);
            var hasOverride = profile?.KeyColors.ContainsKey(key.Name) == true;
            var pen = isSelected ? SelectedPen : hasOverride ? OverridePen : KeyPen;
            dc.DrawRoundedRectangle(FillFor(i, color), pen, rect, radius, radius);

            if (key.Label.Length == 0)
            {
                continue;
            }

            var dark = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B > 140;
            var labels = dark ? _darkLabels : _lightLabels;
            var text = labels[i] ??= CreateLabel(key.Label, unit, rect.Width, dark ? Brushes.Black : Brushes.White, dpi);
            dc.DrawText(text, new Point(rect.Left + 2, rect.Top + (rect.Height - text.Height) / 2));
        }
    }

    /// <summary>Ein Pinsel je Taste, der nur bei Farbwechsel neu angelegt wird.</summary>
    private SolidColorBrush FillFor(int index, RgbColor color)
    {
        if (_fills[index] is { } brush && _fillColors[index] == color)
        {
            return brush;
        }

        brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        brush.Freeze();
        _fills[index] = brush;
        _fillColors[index] = color;
        return brush;
    }

    private static FormattedText CreateLabel(string label, double unit, double keyWidth, Brush brush, double dpi) =>
        new(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelFace, Math.Max(6, unit * 0.26), brush, dpi)
        {
            MaxTextWidth = Math.Max(1, keyWidth - 4),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
        };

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
