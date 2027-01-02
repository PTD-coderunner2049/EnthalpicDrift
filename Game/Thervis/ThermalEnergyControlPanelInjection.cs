using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using EnthalpicDrift.Game.Thersys;
using EnthalpicDrift.Thersys.Shared;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using SE2Core;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace EnthalpicDrift.Game.Thervis;

/// <summary>Adds the selected block's thermal energy to its Control Panel details.</summary>
internal static class ThermalEnergyControlPanelInjection
{
    private const string DetailViewNamespace = "Keen.Game2.Client.UI.TerminalScreen.ControlPanel.BlockDetails.Views.";
    private static readonly Dictionary<Control, TextBlock> EnergyReadouts = new();
    private static readonly Dictionary<Control, Border> ResourceNodeCards = new();
    private static readonly List<WeakReference<object>> KnownViewModels = new();
    private const BindingFlags ReflectionFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static void AttachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen || screen.GetType().FullName is not { } typeName
                || !typeName.StartsWith(DetailViewNamespace, StringComparison.Ordinal)
                || !TryGetRoot(screen, out var root))
                return;

            string shortName = typeName[(typeName.LastIndexOf('.') + 1)..];
            if (string.Equals(shortName, "FunctionalBlockDetailScreen", StringComparison.Ordinal))
            {
                if (!EnergyReadouts.ContainsKey(screen))
                {
                    var readout = new TextBlock
                    {
                        FontSize = 18,
                        Foreground = Brushes.White,
                        TextWrapping = TextWrapping.NoWrap,
                        IsHitTestVisible = false,
                        IsVisible = false,
                    };
                    readout.Loaded += (_, _) =>
                    {
                        ApplyTextStyle(readout);
                        readout.IsVisible = true;
                    };
                    root.Children.Add(readout);
                    EnergyReadouts.Add(screen, readout);
                }
                Refresh(screen);
            }
            else if (string.Equals(shortName, "ResourceNodeBlockDetailScreen", StringComparison.Ordinal)
                && !ResourceNodeCards.ContainsKey(screen))
            {
                var card = CreateResourceNodeCard();
                root.Children.Add(card);
                ResourceNodeCards.Add(screen, card);
            }
        }
        catch (Exception ex)
        {
            ThermalAviationUiLog.Write($"Thermal Control Panel attach failed: {ex}");
        }
    }

    public static void DetachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen)
                return;

            if (EnergyReadouts.Remove(screen, out var readout) && readout.Parent is Panel readoutParent)
                readoutParent.Children.Remove(readout);
            if (ResourceNodeCards.Remove(screen, out var card) && card.Parent is Panel cardParent)
                cardParent.Children.Remove(card);
        }
        catch (Exception ex)
        {
            ThermalAviationUiLog.Write($"Thermal Control Panel detach failed: {ex}");
        }
    }

    /// <summary>Refreshes selected-block values while the Control Panel detail screen is visible.</summary>
    public static void Tick()
    {
        foreach (var screen in EnergyReadouts.Keys.ToArray())
        {
            try { Refresh(screen); }
            catch (Exception ex) { ThermalAviationUiLog.Write($"Thermal Control Panel refresh failed: {ex}"); }
        }
    }

    /// <summary>Refreshes detail views from the Control Panel's actual selection view model.</summary>
    public static void ControlPanelUpdatedPostfix(object __instance)
    {
        try
        {
            RegisterViewModel(__instance);
            foreach (var screen in EnergyReadouts.Keys.ToArray())
            {
                if (OwnsDetailView(__instance, screen))
                    Refresh(screen, __instance);
            }
        }
        catch (Exception ex)
        {
            ThermalAviationUiLog.Write($"Thermal Control Panel view-model refresh failed: {ex}");
        }
    }

    private static void Refresh(Control screen, object? ownerViewModel = null)
    {
        if (!EnergyReadouts.TryGetValue(screen, out var readout))
            return;
        ownerViewModel ??= FindViewModel(screen);
        // XAML resource styles can resolve after OnAttachedToVisualTree. Read
        // the live style on refresh so the added line keeps the detail font.
        ApplyTextStyle(readout);

        if (!TryGetSelectedBlock(screen, ownerViewModel, out var block, out string source))
        {
            readout.Text = "Δh : unavailable";
            LogBinding(screen, $"selected Control Panel block unavailable; {source}", $"unavailable:{source}");
            return;
        }

        if (!BlockThermalEnergyWatch.TryGetBlockKey(block, out string key))
        {
            readout.Text = "Δh : unavailable";
            LogBinding(screen, "selected block has no grid identity", "grid-unavailable");
            return;
        }
        if (!BlockThermalProfileStore.TryGet(block.Definition.Guid.ToString(), out var profile)
            || !BlockThermalStateStore.TryGet(key, out var state))
        {
            readout.Text = "Δh : unavailable";
            LogBinding(screen, $"selected block {key} has no thermal profile/state", $"state-unavailable:{key}");
            return;
        }

        var display = ThermalEnergyDisplayData.Create(state, profile);
        readout.Text = display.IsAvailable
            ? $"ΔH: {display.FormatEnergy()}\nTemperature: {display.FormatTemperature()}"
            : "ΔH: unavailable\nTemperature: unavailable";
        LogBinding(screen,
            display.IsAvailable ? $"selected block {key}; {display.FormatEnergy()}; {display.FormatTemperature()}"
                : $"selected block {key}; thermal display data unavailable",
            display.IsAvailable ? $"available:{key}" : $"invalid:{key}");
    }

    private static bool TryGetSelectedBlock(Control screen, object? ownerViewModel, out CubeBlockComponent block, out string source)
    {
        if (ownerViewModel is not null && TryGetSelectedBlock(ownerViewModel, out block, out source))
            return true;

        if (screen.DataContext is { } detailModel && TryGetFirstTargetBlock(detailModel, out block))
        {
            source = $"{detailModel.GetType().Name}.Model.Blocks";
            return true;
        }

        for (Control? current = screen; current is not null; current = current.GetVisualParent() as Control)
        {
            if (current.DataContext is not { } dataContext)
                continue;

            if (TryGetSelectedBlock(dataContext, out block, out source))
                return true;
        }

        block = null!;
        source = "no owning ControlPanelViewModel found in visual ancestors";
        return false;
    }

    private static void RegisterViewModel(object viewModel)
    {
        for (int i = KnownViewModels.Count - 1; i >= 0; i--)
        {
            if (!KnownViewModels[i].TryGetTarget(out var existing))
                KnownViewModels.RemoveAt(i);
            else if (ReferenceEquals(existing, viewModel))
                return;
        }
        KnownViewModels.Add(new WeakReference<object>(viewModel));
    }

    private static object? FindViewModel(Control screen)
    {
        for (int i = KnownViewModels.Count - 1; i >= 0; i--)
        {
            if (!KnownViewModels[i].TryGetTarget(out var viewModel))
            {
                KnownViewModels.RemoveAt(i);
                continue;
            }
            if (OwnsDetailView(viewModel, screen))
                return viewModel;
        }
        return null;
    }

    private static bool OwnsDetailView(object viewModel, Control screen)
    {
        return ReadMember(viewModel, "DetailModels") is IEnumerable models
            && models.Cast<object?>().Any(model => ReferenceEquals(model, screen.DataContext));
    }

    private static bool TryGetSelectedBlock(object viewModel, out CubeBlockComponent block, out string source)
    {
        if (TryGetFirstTargetBlock(viewModel, out block))
        {
            source = $"{viewModel.GetType().Name}.Model.Blocks";
            return true;
        }

        if (ReadMember(viewModel, "BlockTerminalSelection") is IEnumerable items)
        {
            foreach (object? item in items)
            {
                object? model = ReadMember(item, "Model") ?? item;
                object? entity = ReadMember(model, "Entity") ?? ReadMember(item, "Entity");
                if (TryGetCubeBlock(entity, out block))
                {
                    source = $"{viewModel.GetType().Name}.BlockTerminalSelection";
                    return true;
                }

                object? entityId = ReadMember(model, "EntityId");
                if (ReadMember(entityId, "EntityGuid") is Guid entityGuid
                    && TryGetServerSelectedBlock(entityGuid, out block))
                {
                    source = $"{viewModel.GetType().Name}.BlockTerminalSelection via server model";
                    return true;
                }
            }
            source = $"{viewModel.GetType().Name}.BlockTerminalSelection has no matching live server entity";
            block = null!;
            return false;
        }

        source = $"{viewModel.GetType().Name} has no block selection";
        block = null!;
        return false;
    }

    private static bool TryGetServerSelectedBlock(Guid entityGuid, out CubeBlockComponent block)
    {
        var session = Sessions.Server;
        var controlPanel = session?.SessionComponents.TryGet<StreamedControlPanelSessionComponent>();
        if (controlPanel is not null && ReadMember(controlPanel, "_blockModels") is IEnumerable lists)
        {
            foreach (object? pair in lists)
            {
                object? models = ReadMember(pair, "Value");
                if (models is not IEnumerable serverModels)
                    continue;
                foreach (object? modelPair in serverModels)
                {
                    object? model = ReadMember(modelPair, "Value");
                    object? id = ReadMember(model, "EntityId");
                    if (ReadMember(id, "EntityGuid") is Guid candidate && candidate == entityGuid
                        && TryGetCubeBlock(ReadMember(model, "Entity"), out block))
                        return true;
                }
            }
        }
        block = null!;
        return false;
    }

    private static bool TryGetFirstTargetBlock(object viewModel, out CubeBlockComponent block)
    {
        object? model = ReadMember(viewModel, "Model");
        if (model is not null && ReadMember(model, "Blocks") is IEnumerable blockPairs)
        {
            foreach (object? pair in blockPairs)
            {
                if (pair is ITuple tuple && tuple.Length > 0 && tuple[0] is CubeBlockComponent target)
                {
                    block = target;
                    return true;
                }
            }
        }

        block = null!;
        return false;
    }

    private static bool TryGetCubeBlock(object? entity, out CubeBlockComponent block)
    {
        if (entity is CubeBlockComponent directBlock)
        {
            block = directBlock;
            return true;
        }
        if (entity is not null)
        {
            MethodInfo? tryGet = entity.GetType().GetMethods(ReflectionFlags)
                .FirstOrDefault(method => method.Name == "TryGet" && method.IsGenericMethodDefinition
                    && method.GetParameters().All(parameter => parameter.IsOptional));
            if (tryGet is not null)
            {
                object?[] arguments = tryGet.GetParameters()
                    .Select(parameter => parameter.HasDefaultValue ? parameter.DefaultValue : Activator.CreateInstance(parameter.ParameterType))
                    .ToArray();
                if (tryGet.MakeGenericMethod(typeof(CubeBlockComponent)).Invoke(entity, arguments) is CubeBlockComponent found)
                {
                    block = found;
                    return true;
                }
            }
        }
        block = null!;
        return false;
    }

    private static object? ReadMember(object? instance, string name)
    {
        if (instance is null)
            return null;
        Type type = instance.GetType();
        return type.GetProperty(name, ReflectionFlags)?.GetValue(instance)
            ?? type.GetField(name, ReflectionFlags)?.GetValue(instance);
    }

    private static void LogBinding(Control screen, string message, string signature)
    {
        var diagnostics = Diagnostics.GetValue(screen, static _ => new BindingDiagnostics());
        if (string.Equals(diagnostics.LastSignature, signature, StringComparison.Ordinal))
            return;
        diagnostics.LastSignature = signature;
        ThermalAviationUiLog.Write($"Thermal Control Panel binding [{RuntimeHelpers.GetHashCode(screen)}]: {message}.");
    }

    private static TextBlock? FindTextStyle(Control root)
    {
        if (root is TextBlock text)
            return text;
        if (root is Panel panel)
        {
            foreach (var child in panel.Children.OfType<Control>())
                if (FindTextStyle(child) is { } found)
                    return found;
        }
        else if (root is Decorator { Child: { } child })
            return FindTextStyle(child);
        return null;
    }

    private static void ApplyTextStyle(TextBlock readout)
    {
        if (readout.Parent is not Control parent || FindTextStyle(parent) is not { } style)
            return;
        readout.FontFamily = style.FontFamily;
        readout.FontSize = style.FontSize;
        readout.FontWeight = style.FontWeight;
        readout.Foreground = style.Foreground ?? Brushes.White;
    }

    private static readonly ConditionalWeakTable<Control, BindingDiagnostics> Diagnostics = new();

    private sealed class BindingDiagnostics
    {
        public string? LastSignature { get; set; }
    }

    private static bool TryGetRoot(Control screen, out Panel root)
    {
        if (screen is UserControl { Content: Panel panel })
        {
            root = panel;
            return true;
        }
        root = null!;
        return false;
    }

    // Keep the existing C research card intact while the A/B/D prototype cards are retired.
    private static Border CreateResourceNodeCard() => new()
    {
        Child = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = "PROBE C", Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeight.Bold },
                new TextBlock { Text = "ResourceNodeBlockDetailScreen", Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, FontSize = 11 },
            },
        },
        Background = new SolidColorBrush(Color.FromArgb(245, 25, 35, 45)),
        BorderBrush = new SolidColorBrush(Color.FromRgb(180, 105, 25)),
        BorderThickness = new Thickness(2),
        CornerRadius = new CornerRadius(3),
        Padding = new Thickness(9, 6),
        Margin = new Thickness(12, 12, 12, 128),
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Bottom,
        MaxWidth = 250,
        IsHitTestVisible = false,
        ZIndex = 1000,
    };
}
