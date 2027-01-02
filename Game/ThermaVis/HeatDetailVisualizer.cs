using Avalonia.Controls;
using Avalonia;
using Avalonia.Media;
using DeltaEnthalpy.ThermaVis;
using DeltaEnthalpy.ThermaSys.Shared;
using System.Runtime.CompilerServices;

namespace DeltaEnthalpy.Game.ThermaVis;

/// <summary>Styles and updates the Control Panel's thermal text readout.</summary>
/// <remarks>Readout wording and text appearance live here; gauge styling is independent.</remarks>
internal sealed class HeatDetailVisualizer
{
    private static readonly ConditionalWeakTable<Control, HeatDetailVisualizer> Attached = new();
    private static readonly List<WeakReference<Control>> KnownScreens = new();
    private static readonly Dictionary<string, NativeTextStyle> StyleCache = new(StringComparer.Ordinal);
    private readonly TextBlock _readout;
    private readonly Control _styleRoot;
    private readonly string _styleKey;
    private bool _styleReady;

    private HeatDetailVisualizer(Control screen, Panel root, Control? nativeText, Panel? insertionPanel = null, int insertionIndex = -1)
    {
        _styleRoot = root;
        _styleKey = screen.GetType().FullName ?? screen.GetType().Name;
        _readout = new TextBlock
        {
            FontSize = 18,
            Foreground = Brushes.White,
            TextWrapping = TextWrapping.NoWrap,
            IsHitTestVisible = false,
            IsVisible = StyleCache.ContainsKey(_styleKey),
        };
        if (nativeText is TextBlock source)
        {
            _readout.FontFamily = source.FontFamily;
            _readout.FontSize = source.FontSize;
            _readout.FontWeight = source.FontWeight;
            _readout.Foreground = source.Foreground ?? Brushes.White;
            _readout.Margin = source.Margin;
        }
        _styleReady = ApplyCachedStyle();
        if (!_styleReady && nativeText is TextBlock sourceText)
            CaptureAndApply(sourceText);
        Panel destination = insertionPanel ?? root;
        destination.Children.Insert(insertionIndex >= 0 ? insertionIndex : destination.Children.Count, _readout);
        if (!_styleReady)
        {
            _readout.IsVisible = false;
            _readout.Loaded += (_, _) => TryCaptureNativeStyle();
        }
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
        Attached.Add(screen, new HeatDetailVisualizer(screen, root, nativeText, insertionPanel, insertionIndex));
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
        TryCaptureNativeStyle();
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

    private bool ApplyCachedStyle()
    {
        if (!StyleCache.TryGetValue(_styleKey, out var style)) return false;
        _readout.FontFamily = style.FontFamily;
        _readout.FontSize = style.FontSize;
        _readout.FontWeight = style.FontWeight;
        _readout.Foreground = style.Foreground;
        _readout.Margin = style.Margin;
        return true;
    }

    private void TryCaptureNativeStyle()
    {
        if (_styleReady || FindTextStyle(_styleRoot, _readout) is not { } native || !native.IsLoaded) return;
        CaptureAndApply(native);
    }

    private void CaptureAndApply(TextBlock native)
    {
        var style = new NativeTextStyle(native.FontFamily, native.FontSize, native.FontWeight,
            native.Foreground ?? Brushes.White, native.Margin);
        bool firstCapture = !StyleCache.ContainsKey(_styleKey);
        StyleCache[_styleKey] = style;
        ApplyCachedStyle();
        _styleReady = true;
        _readout.IsVisible = true;
        if (firstCapture)
            ThermalAviatorLog.Write($"Thermal Control Panel style cached [{_styleKey}]: font={style.FontFamily}, size={style.FontSize:0.##}, weight={style.FontWeight}, foreground={style.Foreground}.");
    }

    private sealed record NativeTextStyle(Avalonia.Media.FontFamily FontFamily, double FontSize,
        Avalonia.Media.FontWeight FontWeight, IBrush Foreground, Thickness Margin);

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
