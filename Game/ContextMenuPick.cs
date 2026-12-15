using System;
using System.Linq;
using ECommons.Automation;
using ECommons.UIHelpers.AddonMasterImplementations;
using FFXIVClientStructs.FFXIV.Component.GUI;
using static ECommons.GenericHelpers;

namespace XivHubPluginKit.Game;

/// <summary>
/// Picks "Place" from the <c>ContextMenu</c> the game opens for a bag slot or a storeroom row in
/// furnishing mode. Labels are matched in English only. Framework thread only.
/// </summary>
public static unsafe class ContextMenuPick
{
    private const string AddonName = "ContextMenu";

    /// <summary>Ends the error <see cref="Pick"/> gives for an entry the game greys out.</summary>
    public const string GreyedOut = "is greyed out for this item.";
    private const string PlaceLabel = "Place";
    private const string ReturnToInventoryLabel = "Return to Inventory";

    /// <summary>
    /// A task step: false while the menu isn't ready yet; true once "Place" was fired or the menu
    /// can't offer it, with <paramref name="error"/> set in the second case and the menu closed.
    /// The caller owns the step's deadline.
    /// </summary>
    /// <param name="storeroomRow">True when the menu comes from a storeroom row. That menu reads
    /// "Place", "Return to Inventory", … (ffxiv-knowledge housing.md); any other menu
    /// belongs to something else and is closed unpicked.</param>
    public static bool? PickPlace(ref string? error, bool storeroomRow)
    {
        if (!TryGetAddonByName<AtkUnitBase>(AddonName, out var addon) || !IsAddonReady(addon))
            return false;

        var entries = new AddonMaster.ContextMenu(addon).Entries;
        var seen = string.Join(" | ", entries.Select(e => e.Text));
        KitServices.Trace?.Invoke($"menu entries: {seen}");

        if (storeroomRow && !IsStoreroomMenu(entries))
        {
            error = $"The storeroom menu didn't open; a different menu did (saw: {seen}).";
            // SAFETY: addon is non-null and ready (checked above); Close is an AtkUnitBase member.
            addon->Close(true);
            return true;
        }

        var index = Array.FindIndex(entries, e => string.Equals(e.Text, PlaceLabel, StringComparison.Ordinal));

        if (index < 0)
        {
            error = $"No \"{PlaceLabel}\" in the menu (saw: {seen}).";
            // SAFETY: addon is non-null and ready (checked above); Close is an AtkUnitBase member.
            addon->Close(true);
            return true;
        }

        if (!entries[index].Enabled)
        {
            error = $"\"{PlaceLabel}\" is greyed out for this item.";
            // SAFETY: addon is non-null and ready (checked above); Close is an AtkUnitBase member.
            addon->Close(true);
            return true;
        }

        // ffxiv-knowledge housing.md: the game's own "Place" pick is ContextMenu
        // [Int:0, Int:<entry>, UInt:0]; the entry was entry 0 on both a bag slot and a storeroom row.
        Callback.Fire(addon, true, 0, index, 0u);
        return true;
    }

    /// <summary>
    /// A task step: false while the menu isn't ready; true once <paramref name="label"/> was fired,
    /// or with <paramref name="error"/> set and the menu closed when the menu isn't the one expected
    /// (its first two entries must be <paramref name="first"/> and <paramref name="second"/>) or
    /// the entry is missing or greyed out. Menus recorded in UiCapture session 6aa22b1aef16: a
    /// placed row reads "Store", "Remove"; a storeroom row "Place", "Return to Inventory". The
    /// pick is <c>ContextMenu [Int:0, Int:&lt;entry&gt;, UInt:0]</c>, as for "Place".
    /// </summary>
    public static bool? Pick(string label, string first, string second, ref string? error)
    {
        if (!TryGetAddonByName<AtkUnitBase>(AddonName, out var addon) || !IsAddonReady(addon))
            return false;

        var entries = new AddonMaster.ContextMenu(addon).Entries;
        var seen = string.Join(" | ", entries.Select(e => e.Text));
        KitServices.Trace?.Invoke($"menu entries: {seen}");

        var index = Array.FindIndex(entries, e => string.Equals(e.Text, label, StringComparison.Ordinal));
        var expected = entries.Length > 1
                       && string.Equals(entries[0].Text, first, StringComparison.Ordinal)
                       && string.Equals(entries[1].Text, second, StringComparison.Ordinal);
        if (!expected || index < 0 || !entries[index].Enabled)
        {
            error = !expected ? $"A different menu opened (saw: {seen})."
                : index < 0 ? $"No \"{label}\" in the menu (saw: {seen})."
                : $"\"{label}\" {GreyedOut}";
            // SAFETY: addon is non-null and ready (checked above); Close is an AtkUnitBase member.
            addon->Close(true);
            return true;
        }

        Callback.Fire(addon, true, 0, index, 0u);
        return true;
    }

    /// <summary>
    /// Closes a context menu left open when a run ends, so the next run's pick can only act on a
    /// menu its own click opened.
    /// </summary>
    public static void CloseIfOpen()
    {
        if (!TryGetAddonByName<AtkUnitBase>(AddonName, out var addon) || !IsAddonReady(addon)) return;
        // SAFETY: addon is non-null and ready (checked above); Close is an AtkUnitBase member.
        addon->Close(true);
    }

    private static bool IsStoreroomMenu(AddonMaster.ContextMenu.Entry[] entries) =>
        entries.Length > 1
        && string.Equals(entries[0].Text, PlaceLabel, StringComparison.Ordinal)
        && string.Equals(entries[1].Text, ReturnToInventoryLabel, StringComparison.Ordinal);
}
