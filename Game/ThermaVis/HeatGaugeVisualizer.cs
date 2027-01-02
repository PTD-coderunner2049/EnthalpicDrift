using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DeltaEnthalpy.ThermaSys.Shared;

namespace DeltaEnthalpy.Game.ThermaVis;

/// <summary>Thermal energy bar placed immediately below the native integrity bar.</summary>
internal sealed class HeatGaugeVisualizer
{
    private readonly StackPanel _stack;
    private readonly ProgressBar _integrityBar;
    private readonly Border _bar;
    private readonly Border _frame;
    private readonly Border _baseFill;
    private readonly Border _overheatFill;
    private readonly Border _meltdownFill;
    private readonly List<(Border Marker, double Fraction)> _markers = new();
    private readonly TextBlock? _statusNote;
    private EnthalpyThresholds? _thresholds;
    private double _energyFraction;

    private HeatGaugeVisualizer(StackPanel stack, int integrityIndex, ProgressBar integrityBar, TextBlock? statusText)
    {
        _stack = stack;
        _integrityBar = integrityBar;
        _bar = new Border
        {
            Height = Math.Max(2, integrityBar.Bounds.Height * 0.4),
            Width = Math.Max(1, integrityBar.Bounds.Width),
            BorderBrush = new SolidColorBrush(Color.FromRgb(125, 160, 164)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(12, 18, 22)),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Margin = integrityBar.Margin,
            ClipToBounds = true,
            IsHitTestVisible = false,
        };
        _frame = _bar;
        var segments = new Canvas { ClipToBounds = true, IsHitTestVisible = false };
        _baseFill = new Border { Height = 6 };
        _overheatFill = new Border { Height = 6 };
        _meltdownFill = new Border { Height = 6 };
        segments.Children.Add(_baseFill);
        segments.Children.Add(_overheatFill);
        segments.Children.Add(_meltdownFill);
        _bar.Child = segments;
        _bar.SizeChanged += (_, _) => UpdatePositions();
        integrityBar.SizeChanged += (_, _) =>
        {
            _bar.Width = Math.Max(1, integrityBar.Bounds.Width);
            _bar.Height = Math.Max(3, integrityBar.Bounds.Height * 0.4);
            UpdatePositions();
        };

        // Insert as the next StackPanel row. Stretch alignment gives it the same
        // available width as the native ProgressBar, without overlay offsets.
        stack.Children.Insert(integrityIndex + 1, _bar);

        if (statusText is not null)
        {
            int statusIndex = stack.Children.IndexOf(statusText);
            _statusNote = new TextBlock
            {
                FontSize = statusText.FontSize,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                IsHitTestVisible = false,
            };
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 0 };
            stack.Children.RemoveAt(statusIndex);
            row.Children.Add(statusText);
            row.Children.Add(_statusNote);
            stack.Children.Insert(statusIndex, row);
        }
    }

    public static HeatGaugeVisualizer Attach(StackPanel stack, int integrityIndex, TextBlock? statusText)
    {
        var integrityBar = (ProgressBar)stack.Children[integrityIndex];
        var result = new HeatGaugeVisualizer(stack, integrityIndex, integrityBar, statusText);
        result.SetUnavailable();
        return result;
    }

    public void Update(ThermalEnergyDisplayData data, BlockThermalProfile? profile, ThermalFlag flag, string? statusNote)
    {
        _thresholds = profile?.Thresholds;
        double energy = data.IsAvailable ? data.ThermalEnergyMj : 0;
        double limit = _thresholds?.C_l ?? data.EnergyLimitMj;
        _energyFraction = data.IsAvailable && limit > 0 ? Math.Clamp(energy / limit, 0, 1) : 0;
        Color normalColor = _thresholds is { } thresholds
            ? energy < thresholds.C_z ? Color.FromRgb(175, 80, 230)
            : energy < thresholds.C_f ? Color.FromRgb(40, 165, 240)
            : Color.FromRgb(255, 205, 55)
            : FlagColor(flag);
        bool pastCs = _thresholds is { } t1 && energy >= t1.C_s;
        bool pastCm = _thresholds is { } t2 && energy >= t2.C_m;
        bool meltdown = flag == ThermalFlag.Meltdown;
        bool deepfreeze = flag == ThermalFlag.Deepfreeze;
        Color meltdownColor = FlagColor(ThermalFlag.Meltdown);
        Color overheatColor = Color.FromRgb(255, 205, 55);
        _frame.BorderBrush = new SolidColorBrush(deepfreeze ? FlagColor(ThermalFlag.Deepfreeze) : meltdown ? meltdownColor : Color.FromRgb(125, 160, 164));
        _baseFill.Background = new SolidColorBrush(deepfreeze ? FlagColor(ThermalFlag.Deepfreeze) : meltdown ? meltdownColor : normalColor);
        _overheatFill.Background = new SolidColorBrush(deepfreeze ? FlagColor(ThermalFlag.Deepfreeze) : meltdown ? meltdownColor : overheatColor);
        _meltdownFill.Background = new SolidColorBrush(deepfreeze ? FlagColor(ThermalFlag.Deepfreeze) : meltdownColor);
        if (deepfreeze)
        {
            _baseFill.IsVisible = _overheatFill.IsVisible = _meltdownFill.IsVisible = data.IsAvailable;
            _energyFraction = data.IsAvailable ? 1 : 0;
        }
        else
        {
            _baseFill.IsVisible = data.IsAvailable;
            _overheatFill.IsVisible = data.IsAvailable && pastCs;
            _meltdownFill.IsVisible = data.IsAvailable && pastCm;
        }
        SetMarkers(_thresholds, profile is not null);
        if (_statusNote is not null)
        {
            _statusNote.Text = string.IsNullOrWhiteSpace(statusNote) ? string.Empty : $" [{statusNote}]";
            _statusNote.Foreground = new SolidColorBrush(FlagColor(flag));
        }
        UpdatePositions();
    }

    public void SetUnavailable(string note = "No heat value") => Update(default, null, ThermalFlag.None, note);

    private void SetMarkers(EnthalpyThresholds? values, bool available)
    {
        foreach (var marker in _markers)
            ((Canvas)_bar.Child!).Children.Remove(marker.Marker);
        _markers.Clear();
        if (!available || values is not { } thresholds || thresholds.C_l <= 0) return;
        AddMarker(thresholds.C_z, thresholds.C_l, Color.FromRgb(175, 80, 230));
        AddMarker(thresholds.C_f, thresholds.C_l, Color.FromRgb(40, 165, 240));
        AddMarker(thresholds.C_s, thresholds.C_l, Color.FromRgb(255, 205, 55));
        AddMarker(thresholds.C_m, thresholds.C_l, FlagColor(ThermalFlag.Meltdown));
        UpdatePositions();
    }

    private void AddMarker(double value, double limit, Color color)
    {
        if (!double.IsFinite(value) || value <= 0 || value >= limit) return;
        var marker = new Border { Width = 2, Height = 10, Background = new SolidColorBrush(color), IsHitTestVisible = false };
        ((Canvas)_bar.Child!).Children.Add(marker);
        _markers.Add((marker, value / limit));
    }

    private void UpdatePositions()
    {
        if (_bar.Child is not Canvas canvas || canvas.Bounds.Width <= 0 || canvas.Bounds.Height <= 0) return;
        double width = canvas.Bounds.Width;
        double y = 0;
        _baseFill.Height = canvas.Bounds.Height;
        _overheatFill.Height = canvas.Bounds.Height;
        _meltdownFill.Height = canvas.Bounds.Height;
        double cs = _thresholds?.C_s ?? 0;
        double cm = _thresholds?.C_m ?? 0;
        double cl = _thresholds?.C_l ?? 0;
        double energy = cl > 0 ? _energyFraction * cl : 0;
        double baseEnd = cl > 0 ? Math.Clamp(Math.Min(energy, cs) / cl, 0, 1) : _energyFraction;
        double overStart = cl > 0 ? cs / cl : 1;
        double overEnd = cl > 0 ? Math.Clamp(Math.Min(energy, cm) / cl, overStart, 1) : overStart;
        double meltStart = cl > 0 ? cm / cl : 1;
        double meltEnd = _energyFraction;
        Place(_baseFill, 0, baseEnd, width, y);
        Place(_overheatFill, overStart, overEnd, width, y);
        Place(_meltdownFill, meltStart, meltEnd, width, y);
        foreach (var marker in _markers)
        {
            Canvas.SetLeft(marker.Marker, Math.Clamp(width * marker.Fraction - marker.Marker.Width / 2, 0, width - marker.Marker.Width));
            Canvas.SetTop(marker.Marker, Math.Max(0, canvas.Bounds.Height - marker.Marker.Height));
        }
    }

    private static void Place(Border fill, double start, double end, double width, double y)
    {
        Canvas.SetLeft(fill, width * start);
        Canvas.SetTop(fill, y);
        fill.Width = Math.Max(0, width * (end - start));
    }

    private static Color FlagColor(ThermalFlag flag) => flag switch
    {
        ThermalFlag.Deepfreeze => Color.FromRgb(175, 80, 230),
        ThermalFlag.Frozen => Color.FromRgb(40, 165, 240),
        ThermalFlag.Overheated => Color.FromRgb(245, 55, 65),
        ThermalFlag.Meltdown => Color.FromRgb(245, 35, 45),
        _ => Color.FromRgb(255, 205, 55),
    };
}
