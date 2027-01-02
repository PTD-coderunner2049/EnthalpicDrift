using Avalonia.Controls;
using Avalonia.Media;
using DeltaEnthalpy.ThermaSys.Shared;
using System.Runtime.CompilerServices;

namespace DeltaEnthalpy.Game.ThermaVis;

/// <summary>Styles and updates the Control Panel's thermal text readout.</summary>
/// <remarks>Readout wording and text appearance live here; gauge styling is independent.</remarks>
internal sealed class HeatDetailVisualizer
{
    private static readonly ConditionalWeakTable<Control, HeatDetailVisualizer> Attached = new();
    private static readonly List<WeakReference<Control>> KnownScreens = new();
    private readonly TextBlock _readout;
    private readonly Control _styleRoot;

    private HeatDetailVisualizer(Panel root, Control? nativeText, Panel? insertionPanel = null, int insertionIndex = -1)
    {
        _styleRoot = root;
        _readout = new TextBlock
        {
            FontSize = 18,
            Foreground = Brushes.White,
            TextWrapping = TextWrapping.NoWrap,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        if (nativeText is TextBlock source)
        {
            _readout.FontFamily = source.FontFamily;
            _readout.FontSize = source.FontSize;
            _readout.FontWeight = source.FontWeight;
            _readout.Foreground = source.Foreground ?? Brushes.White;
            _readout.Margin = source.Margin;
        }
        ApplyStyle();
        Panel destination = insertionPanel ?? root;
        destination.Children.Insert(insertionIndex >= 0 ? insertionIndex : destination.Children.Count, _readout);
        _readout.Loaded += (_, _) =>
        {
            ApplyStyle();
            _readout.IsVisible = true;
        };
    }

    public static IEnumerable<Control> Screens
    {
        get
        {
            for (int i = KnownScreens.Count - 1; i >= 0; i--)
            {
                if (!KnownScreens[i].TryGetTarget(out var screen)) { KnownScreens.RemoveAt(i); continue; }
                if (Attached.TryGetValue(screen, out _)) yield return screen;
            }
        }
    }

    public static void Attach(Control screen, Panel root, Control? nativeText = null, Panel? insertionPanel = null, int insertionIndex = -1)
    {
        if (Attached.TryGetValue(screen, out _)) return;
        Attached.Add(screen, new HeatDetailVisualizer(root, nativeText, insertionPanel, insertionIndex));
        KnownScreens.Add(new WeakReference<Control>(screen));
    }

    public static bool TryGet(Control screen, out HeatDetailVisualizer visualizer) => Attached.TryGetValue(screen, out visualizer!);

    public static void Detach(Control screen)
    {
        if (!Attached.TryGetValue(screen, out var visualizer) || !Attached.Remove(screen)) return;
        if (visualizer._readout.Parent is Panel parent) parent.Children.Remove(visualizer._readout);
    }

    public void Update(ThermalEnergyDisplayData display, ThermalFlag flag)
    {
        ApplyStyle();
        string status = flag switch
        {
            ThermalFlag.Deepfreeze => "Deepfreeze",
            ThermalFlag.Frozen => "Frozen",
            ThermalFlag.Overheated => "Overheated",
            ThermalFlag.Meltdown => "Meltdown",
            _ => "Norminal",
        };
        _readout.Text = display.IsAvailable
            ? $"{status}: {display.FormatTemperature()}\nΔH: {display.FormatEnergy()}"
            : $"{status}: Temperature unavailable\nΔH: unavailable";
        // Keep the native Control Panel text color. Flag color belongs to the gauge annotation.
    }

    private void ApplyStyle()
    {
        Control? parent = _readout.Parent as Control;
        if (parent is null || FindTextStyle(parent, _readout) is not { } style) return;
        _readout.FontFamily = style.FontFamily;
        _readout.FontSize = style.FontSize;
        _readout.FontWeight = style.FontWeight;
        _readout.Foreground = style.Foreground ?? Brushes.White;
    }

    private static TextBlock? FindTextStyle(Control root, TextBlock excluded)
    {
        if (root is TextBlock text) return ReferenceEquals(text, excluded) ? null : text;
        if (root is Panel panel)
            foreach (Control child in panel.Children.OfType<Control>())
                if (FindTextStyle(child, excluded) is { } found) return found;
        if (root is Decorator { Child: { } childControl }) return FindTextStyle(childControl, excluded);
        return null;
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
