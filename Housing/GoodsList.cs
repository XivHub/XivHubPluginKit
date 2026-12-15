using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using ECommons.Automation;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.ReadOnly;
using static ECommons.GenericHelpers;

namespace XivHubPluginKit.Housing;

public enum GoodsTab
{
    Closed,
    Placed,
    Storeroom,
}

/// <summary>
/// Tracks the HousingGoods (furnishing list) addon: which tab is open and the list's contents from
/// StringArrayData 65 (ffxiv-knowledge housing.md). What to keep from each read is the plugin's
/// (<see cref="Read"/>). Framework thread only.
/// </summary>
public sealed unsafe class GoodsList : IDisposable
{
    public const string AddonName = "HousingGoods";

    // ffxiv-knowledge housing.md: refresh AtkValue 3 is a bitfield, bit 0 set for Indoor Furnishings and bit 1
    // for the Storeroom tab (1 and 3 inside, 0 and 2 outside); callback [Int:11] toggles the tab.
    private const int TabValueIndex = 3;
    private const uint StoreroomTabBit = 2;
    private const uint MaxTabValue = 3;
    private const int ToggleTabCallback = 11;
    // Setup and refresh AtkValue 6 is the list's loading text, "Please wait..." in English.
    private const int WaitTextValueIndex = 6;
    // Longest wait for a toggle's refresh. Past it the toggle counts as lost and another may fire,
    // so one missed refresh can't block the tab switch until the list closes.
    private const long ToggleTabPendingMs = 2000;

    // Entries before the range entry are fixtures and other list state (ffxiv-knowledge
    // housing.md); GoodsListSnapshot.Parse reads only from RangeEntry on.
    private const int FirstReadEntry = GoodsListSnapshot.RangeEntry;

    private string? lastFailure;

    // [Int:11] toggles rather than selects, and Tab only changes on the refresh that follows, so a
    // second toggle fired before that refresh would switch the list back to Placed. TickCount64
    // when the toggle fired; null when none is waiting for its refresh.
    private long? toggleTabFiredAtMs;

    public GoodsTab Tab { get; private set; } = GoodsTab.Closed;

    private readonly IAddonLifecycle addonLifecycle;

    /// <summary>
    /// Raised on every setup and refresh of the list (and once at construction when it is already
    /// open) with the tab and the list parsed from the same update. The list may still be filling:
    /// check it against the tab's live containers (<see cref="StoreroomListCheck"/>) before keeping it.
    /// </summary>
    public event Action<GoodsTab, GoodsListSnapshot>? Read;

    public GoodsList(IAddonLifecycle addonLifecycle, IFramework framework)
    {
        this.addonLifecycle = addonLifecycle;
        addonLifecycle.RegisterListener(AddonEvent.PostSetup, AddonName, OnSetupOrRefresh);
        addonLifecycle.RegisterListener(AddonEvent.PostRefresh, AddonName, OnSetupOrRefresh);
        addonLifecycle.RegisterListener(AddonEvent.PreFinalize, AddonName, OnFinalize);
        // Plugin construction can run off the framework thread; addon memory is read on it.
        _ = framework.RunOnFrameworkThread(SeedTab);
    }

    public void Dispose()
    {
        addonLifecycle.UnregisterListener(AddonEvent.PostSetup, AddonName, OnSetupOrRefresh);
        addonLifecycle.UnregisterListener(AddonEvent.PostRefresh, AddonName, OnSetupOrRefresh);
        addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, AddonName, OnFinalize);
    }

    /// <summary>
    /// Parses StringArrayData 65 as it is now. Null when the array is missing, shorter than the
    /// first row entry, or its count entry doesn't parse (the index may move after a game patch).
    /// Records nothing: the per-house cap and storeroom list are kept only from a setup or refresh,
    /// where <see cref="Tab"/> and the array come from the same update.
    /// </summary>
    public GoodsListSnapshot? ReadSnapshot()
    {
        var array = ListArray(out var error);
        if (array == null) return Fail(error!);

        // SAFETY: ListArray returned a non-null array with a non-null StringArray.
        var size = array->Size;
        var entries = new string?[size];
        for (var i = FirstReadEntry; i < size; i++)
        {
            // SAFETY: StringArray is non-null and i < Size; a null entry reads as HasValue false.
            var entry = array->StringArray[i];
            entries[i] = entry.HasValue ? new ReadOnlySeStringSpan(entry.AsSpan()).ExtractText() : null;
        }

        var snapshot = GoodsListSnapshot.Parse(entries);
        if (snapshot == null)
            return Fail($"entry {GoodsListSnapshot.CountEntry} is '{entries[GoodsListSnapshot.CountEntry]}'");

        lastFailure = null;
        return snapshot;
    }

    /// <summary>
    /// One entry of StringArrayData 65 as plain text (SeString payloads dropped), read this frame.
    /// Null when the array is unreadable, the index is past its size, or the entry is empty.
    /// </summary>
    public string? ReadEntry(int index)
    {
        var array = ListArray(out _);
        // SAFETY: ListArray returned a non-null array; Size bounds StringArray.
        if (array == null || index < 0 || index >= array->Size) return null;

        // SAFETY: StringArray is non-null and index < Size; a null entry reads as HasValue false.
        var entry = array->StringArray[index];
        return entry.HasValue ? new ReadOnlySeStringSpan(entry.AsSpan()).ExtractText() : null;
    }

    /// <summary>
    /// The text the list shows while the game is still filling it ("Please wait..." in English),
    /// taken from the addon's own AtkValues so it follows the client language. Null when the list
    /// is closed or the value isn't a string.
    /// </summary>
    public string? WaitText()
    {
        if (!TryGetAddonByName<AtkUnitBase>(AddonName, out var addon) || !IsAddonReady(addon)) return null;

        // SAFETY: addon is non-null and ready (checked above); AtkValues and AtkValuesCount are
        // fields of AtkUnitBase, and the index is bounded by AtkValuesCount before reading.
        if (addon->AtkValues == null || addon->AtkValuesCount <= WaitTextValueIndex) return null;
        var value = addon->AtkValues[WaitTextValueIndex];
        if (value.Type is not (AtkValueType.String or AtkValueType.ConstString or AtkValueType.ManagedString)) return null;

        // SAFETY: value is a string AtkValue of a ready addon, so String points at its text or is null.
        return value.String.HasValue ? new ReadOnlySeStringSpan(value.String.AsSpan()).ExtractText() : null;
    }

    /// <summary>StringArrayData 65 when it holds at least the first row entry, else null and why.</summary>
    private static StringArrayData* ListArray(out string? error)
    {
        error = null;
        var stage = AtkStage.Instance();
        if (stage == null)
        {
            error = "no AtkStage";
            return null;
        }

        // SAFETY: stage is non-null; AtkArrayDataHolder is a pointer field of AtkStage.
        var holder = stage->AtkArrayDataHolder;
        if (holder == null)
        {
            error = "no AtkArrayDataHolder";
            return null;
        }

        // SAFETY: holder is non-null; StringArrayCount bounds StringArrays, checked before indexing.
        if (holder->StringArrayCount <= GoodsListSnapshot.ArrayIndex || holder->StringArrays == null)
        {
            error = $"string array count {holder->StringArrayCount}";
            return null;
        }

        // SAFETY: StringArrays is non-null and ArrayIndex < StringArrayCount.
        var array = holder->StringArrays[GoodsListSnapshot.ArrayIndex];
        if (array == null)
        {
            error = "string array 65 is null";
            return null;
        }

        // SAFETY: array is non-null; Size bounds StringArray, checked before indexing.
        if (array->Size <= GoodsListSnapshot.FirstRowEntry || array->StringArray == null)
        {
            error = $"string array 65 size {array->Size}";
            return null;
        }

        return array;
    }

    /// <summary>
    /// Switches the list from the Placed tab to the Storeroom tab, which loads the storeroom
    /// containers (ffxiv-knowledge housing.md). False when the list isn't open on Placed, or a
    /// toggle already fired and its refresh hasn't arrived.
    /// </summary>
    public bool OpenStoreroomTab() => SwitchTo(GoodsTab.Storeroom);

    /// <summary>
    /// Switches the open list to <paramref name="tab"/> with the toggle callback. False when the
    /// list is closed, already on that tab, or a toggle already fired and its refresh hasn't
    /// arrived (a second toggle would switch it back).
    /// </summary>
    public bool SwitchTo(GoodsTab tab)
    {
        if (tab == GoodsTab.Closed || ToggleTabPending || Tab == GoodsTab.Closed || Tab == tab) return false;
        if (!TryGetAddonByName<AtkUnitBase>(AddonName, out var addon) || !IsAddonReady(addon)) return false;

        Callback.Fire(addon, true, ToggleTabCallback);
        toggleTabFiredAtMs = Environment.TickCount64;
        return true;
    }

    private bool ToggleTabPending =>
        toggleTabFiredAtMs is { } firedAt && Environment.TickCount64 - firedAt < ToggleTabPendingMs;

    private void OnSetupOrRefresh(AddonEvent type, AddonArgs args)
    {
        var (count, values) = args switch
        {
            AddonSetupArgs setup => (setup.AtkValueCount, setup.AtkValues),
            AddonRefreshArgs refresh => (refresh.AtkValueCount, refresh.AtkValues),
            _ => (0u, nint.Zero),
        };
        ApplyTabValue((AtkValue*)values, count, type.ToString());
        toggleTabFiredAtMs = null;

        RecordSnapshot();
    }

    private void OnFinalize(AddonEvent type, AddonArgs args)
    {
        SetTab(GoodsTab.Closed, type.ToString());
        toggleTabFiredAtMs = null;
    }

    /// <summary>
    /// Picks up the tab when HousingGoods is already open as the plugin loads, since its setup
    /// and refresh events have passed by then.
    /// </summary>
    private void SeedTab()
    {
        if (!TryGetAddonByName<AtkUnitBase>(AddonName, out var addon) || !IsAddonReady(addon)) return;

        // SAFETY: addon is non-null and ready (checked above); AtkValues and AtkValuesCount are
        // fields of AtkUnitBase, and ApplyTabValue null-checks AtkValues and bounds the index.
        ApplyTabValue(addon->AtkValues, addon->AtkValuesCount, "open at load");

        RecordSnapshot();
    }

    private void RecordSnapshot()
    {
        if (Tab == GoodsTab.Closed || ReadSnapshot() is not { } snapshot) return;
        Read?.Invoke(Tab, snapshot);
    }

    /// <summary>Sets <see cref="Tab"/> from AtkValue 3 of the addon's values, if it is a UInt.</summary>
    private void ApplyTabValue(AtkValue* values, uint count, string source)
    {
        if (count <= TabValueIndex || values == null) return;

        // SAFETY: values is non-null and holds count > TabValueIndex AtkValues (the addon's own
        // values: its setup/refresh arguments, valid for the duration of that callback, or
        // AtkUnitBase.AtkValues of a ready addon).
        var value = values[TabValueIndex];
        if (value.Type != AtkValueType.UInt || value.UInt > MaxTabValue) return;

        var tab = (value.UInt & StoreroomTabBit) != 0 ? GoodsTab.Storeroom : GoodsTab.Placed;
        SetTab(tab, $"{source} value {value.UInt}");
    }

    private void SetTab(GoodsTab tab, string source)
    {
        if (tab == Tab) return;
        KitServices.Trace?.Invoke($"HousingGoods tab {Tab} -> {tab} ({source})");
        Tab = tab;
    }

    /// <summary>Logs a parse failure once per distinct reason and returns null.</summary>
    private GoodsListSnapshot? Fail(string reason)
    {
        if (reason != lastFailure)
        {
            lastFailure = reason;
            KitServices.Trace?.Invoke($"HousingGoods list unreadable: {reason}");
        }
        return null;
    }
}
