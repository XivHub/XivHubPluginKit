using System;
using System.Collections.Generic;
using ECommons.Automation;
using ECommons.Throttlers;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;
using static ECommons.GenericHelpers;

namespace XivHubPluginKit.Housing;

/// <summary>
/// Opens and closes the furnishing list (HousingGoods) the way the player does: the main menu's
/// Housing entry (the MainCommand row named "Housing", 44 today) opens <c>HousingMenu</c>, whose "Indoor Furnishings" entry,
/// <c>HousingMenu [Int:&lt;entry&gt;]</c>, enters furnishing mode with the list open
/// (<c>HousingLayout</c> and <c>HousingGoods</c>); <c>HousingGoods [Int:-1]</c> then
/// <c>HousingLayout [Int:-2]</c> leave it. Recorded in UiCapture session 6aa22b1aef16
/// (<c>furnisher-clearout</c>). Labels are matched in English only. Framework thread only.
/// </summary>
public static unsafe class HousingMenuOpen
{
    private const string HousingCommandName = "Housing";

    private const string MenuAddon = "HousingMenu";
    private const string LayoutAddon = "HousingLayout";
    // HousingMenu setup and refresh: AtkValue 3 is the entry count, the entries' labels start at 7.
    private const int EntryCountValue = 3;
    private const int FirstEntryValue = 7;
    private const int CloseMenuCallback = -32;
    private const int CloseListCallback = -1;
    private const int CloseLayoutCallback = -2;

    public const string IndoorLabel = "Indoor Furnishings";
    public const string OutdoorLabel = "Outdoor Furnishings";

    /// <summary>
    /// Asks the game to open the Housing menu. False with <paramref name="error"/> when the
    /// MainCommand sheet has no row named "Housing" (looked up by name, never by a fixed id: the
    /// Social menu's AtkValues carry another number per entry, 52 for Housing, which is the
    /// "UI Settings" command) or it isn't unlocked.
    /// </summary>
    public static bool RequestMenu(out string? error)
    {
        error = null;
        if (HousingCommand() is not { } command)
        {
            error = "This client has no Housing main command; open the furnishing list by hand.";
            return false;
        }

        var ui = UIModule.Instance();
        if (ui == null || !ui->IsMainCommandUnlocked(command))
        {
            error = "The Housing menu isn't available here.";
            return false;
        }
        KitServices.Trace?.Invoke($"housing menu: main command {command}");
        ui->ExecuteMainCommand(command);
        return true;
    }

    private static uint? housingCommand;

    /// <summary>The MainCommand row named "Housing" (44 on the English client), cached.</summary>
    private static uint? HousingCommand()
    {
        if (housingCommand != null) return housingCommand;
        foreach (var row in KitServices.DataManager.GetExcelSheet<MainCommand>())
        {
            if (row.Name.ExtractText() != HousingCommandName) continue;
            housingCommand = row.RowId;
            break;
        }
        return housingCommand;
    }

    /// <summary>
    /// A task step: false while the Housing menu isn't ready; true once the entry labelled
    /// <paramref name="label"/> was picked, or with <paramref name="error"/> set and the menu closed
    /// when it has no such entry.
    /// </summary>
    public static bool PickEntry(string label, ref string? error)
    {
        if (!TryGetAddonByName<AtkUnitBase>(MenuAddon, out var menu) || !IsAddonReady(menu)) return false;

        var entries = Entries(menu);
        var index = entries.IndexOf(label);
        if (index < 0)
        {
            error = $"The Housing menu has no \"{label}\" (saw: {string.Join(" | ", entries)}).";
            Callback.Fire(menu, true, CloseMenuCallback);
            return true;
        }
        KitServices.Trace?.Invoke($"housing menu: picking {label} at {index} of {string.Join(" | ", entries)}");
        Callback.Fire(menu, true, index);
        return true;
    }

    /// <summary>Whether the Housing menu is open and ready for a pick.</summary>
    public static bool MenuOpen() => TryGetAddonByName<AtkUnitBase>(MenuAddon, out var menu) && IsAddonReady(menu);

    /// <summary>
    /// Leaves the furnishing list and furnishing mode, then the Housing menu, which the game
    /// brings back up when the list closes (UiCapture session 93661ce75fd7). True once none of the
    /// three is open; sending the Housing command while the menu is up would close it instead.
    /// </summary>
    public static bool Close()
    {
        // A window takes a few frames to go once its close fires; firing again meanwhile could
        // reach whatever opens next, so each close fires at most every half second.
        if (TryGetAddonByName<AtkUnitBase>(GoodsList.AddonName, out var goods) && IsAddonReady(goods))
        {
            if (EzThrottler.Throttle("KitHousingCloseGoods", 500)) Callback.Fire(goods, true, CloseListCallback);
            return false;
        }
        if (TryGetAddonByName<AtkUnitBase>(LayoutAddon, out var layout) && IsAddonReady(layout))
        {
            if (EzThrottler.Throttle("KitHousingCloseLayout", 500)) Callback.Fire(layout, true, CloseLayoutCallback);
            return false;
        }
        if (TryGetAddonByName<AtkUnitBase>(MenuAddon, out var menu) && IsAddonReady(menu))
        {
            if (EzThrottler.Throttle("KitHousingCloseMenu", 500)) Callback.Fire(menu, true, CloseMenuCallback);
            return false;
        }
        return !TryGetAddonByName<AtkUnitBase>(GoodsList.AddonName, out _)
               && !TryGetAddonByName<AtkUnitBase>(LayoutAddon, out _)
               && !TryGetAddonByName<AtkUnitBase>(MenuAddon, out _);
    }

    private static List<string> Entries(AtkUnitBase* menu)
    {
        var labels = new List<string>();
        // SAFETY: menu is non-null and ready; every read is bounded by AtkValuesCount.
        if (menu->AtkValues == null || menu->AtkValuesCount <= EntryCountValue) return labels;
        var count = menu->AtkValues[EntryCountValue].Int;
        for (var i = 0; i < count && FirstEntryValue + i < menu->AtkValuesCount; i++)
        {
            var value = menu->AtkValues[FirstEntryValue + i];
            labels.Add(value.Type is AtkValueType.String or AtkValueType.ConstString or AtkValueType.ManagedString
                ? value.GetValueAsString()
                : "");
        }
        return labels;
    }
}
