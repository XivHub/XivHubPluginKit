using System;
using System.Numerics;
using Dalamud.Plugin.Services;

namespace XivHubPluginKit.Housing;

/// <summary>
/// The housing layout tool's <c>PlaceItem</c> as a direct call, plus the position write that
/// precedes it. Resolved once from ReMakePlace 7.5.1's signature (<c>ReMakePlacePlugin.cs:130</c>);
/// when the signature is missing every call refuses and <see cref="Resolved"/> is false.
/// Framework thread only.
/// </summary>
public sealed unsafe class HousingNative : IDisposable
{
    private const string PlaceItemSignature =
        "48 89 5C 24 10 48 89 74 24 18 57 48 83 EC 20 4C 8B 41 18 33 FF 0F B6 F2";

    // ReMakePlace 7.5.1 ReMakePlacePlugin.cs SelectItem: (housing*, item*) makes a placed
    // piece the layout tool's active item, as clicking it in Rotate mode does.
    private const string SelectItemSignature = "48 85 D2 0F 84 ?? ?? ?? ?? 53 41 56 48 83 EC ?? 48 89 6C 24";

    // ReMakePlace 7.5.1 Objects/Structs.cs HousingItemStruct.Position. The active item is a
    // SharedGroupLayoutInstance (PlaceItem's callee 0x140705d50 walks its child list at +0x90
    // and recurses into type-6 SharedGroup children), whose ClientStructs Transform sits at
    // +0x50 with Translation first; the game writes a Vector3 at +0x50 and a Quaternion at
    // +0x60 on such an instance at 0x140729090 (2026.09.15 binary).
    private const int ItemPositionOffset = 0x50;

    // The second argument is read only as its low byte (movzx esi,dl at 0x14072c525): it picks
    // the failure branch when the spot is invalid, and the function places [housing+0x18]
    // (ActiveItem) itself.
    private delegate* unmanaged<nint, nint, void> placeItem;
    private delegate* unmanaged<nint, nint, void> selectItem;

    public bool Resolved => placeItem != null;

    /// <summary>Both calls a move of a placed piece needs were found.</summary>
    public bool CanMove => placeItem != null && selectItem != null;

    private readonly IPluginLog log;

    public HousingNative(ISigScanner sigScanner, IPluginLog log)
    {
        this.log = log;
        if (sigScanner.TryScanText(PlaceItemSignature, out var address))
            placeItem = (delegate* unmanaged<nint, nint, void>)address;
        else
            log.Warning("PlaceItem signature not found; placing furniture by code is off.");
        if (sigScanner.TryScanText(SelectItemSignature, out var select))
            selectItem = (delegate* unmanaged<nint, nint, void>)select;
        else
            log.Warning("SelectItem signature not found; moving placed furniture by code is off.");
    }

    /// <summary>
    /// Makes the placed piece at <paramref name="item"/> (its layout instance,
    /// <see cref="PlacedPieces"/>) the active item. Only in Rotate mode, where ReMakePlace 7.5.1
    /// moves pieces; false without calling otherwise.
    /// </summary>
    public bool SelectPlaced(nint item)
    {
        var call = selectItem;
        var housing = HousingLayout.StructPtr();
        if (call == null || housing == null || item == 0) return false;
        if (HousingLayout.Read() is not { Mode: LayoutMode.Rotate }) return false;

        // SAFETY: call was resolved from a unique signature and is the game's SelectItem(housing*,
        // item*), which ReMakePlace calls the same way; housing was read this frame; item was read
        // this frame from a live housing object (PlacedPieces) and is non-zero.
        call((nint)housing, item);
        return true;
    }

    /// <summary>
    /// Places the active item where its position says, in Rotate mode, after
    /// <see cref="SelectPlaced"/> and <see cref="WriteActiveItemPosition"/>: ReMakePlace 7.5.1's
    /// SetItemPosition. False without calling unless an item is active in Rotate mode.
    /// </summary>
    public bool PlaceMoved()
    {
        var call = placeItem;
        var housing = HousingLayout.StructPtr();
        if (call == null || housing == null) return false;
        if (HousingLayout.Read() is not { Mode: LayoutMode.Rotate } state || state.ActiveItem == 0) return false;

        // SAFETY: as in PlaceActiveItem; the active item is the piece SelectPlaced chose.
        call((nint)housing, 0);
        return true;
    }

    /// <summary>
    /// Places the item on the layout tool's cursor, as the game's own confirm click does:
    /// UiCapture recordings (ffxiv-knowledge housing.md) logged the game calling <c>PlaceItem(housing, 0)</c>
    /// for every bag placement confirmed by hand. The context menu's "Place" has already
    /// selected the item, so the active item is the right target. Returns false without
    /// calling when the function is unresolved, the struct is absent, the mode isn't
    /// <see cref="LayoutMode.Place"/>, or nothing is active.
    /// </summary>
    public bool PlaceActiveItem()
    {
        var call = placeItem;
        if (call == null) return false;

        var housing = HousingLayout.StructPtr();
        if (housing == null) return false;

        var state = HousingLayout.Read();
        if (state is not { Mode: LayoutMode.Place } || state.Value.ActiveItem == 0) return false;

        // SAFETY: call was resolved from a unique signature at construction and is the game's
        // PlaceItem(housing*, byte); housing was null-checked above this frame and is the
        // struct the game passes itself; ActiveItem was checked non-zero so the function takes
        // its placement path instead of the empty-cursor reset.
        call((nint)housing, 0);
        return true;
    }

    /// <summary>
    /// Writes <paramref name="pos"/> to the cursor item's position, as ReMakePlace 7.5.1
    /// <c>Memory.WritePosition</c> does before its <c>PlaceItem</c>. Returns false without
    /// writing unless the mode is <see cref="LayoutMode.Place"/> (a piece on the cursor) or
    /// <see cref="LayoutMode.Rotate"/> (a placed piece being moved) and an item is active.
    /// </summary>
    public bool WriteActiveItemPosition(Vector3 pos)
    {
        var state = HousingLayout.Read();
        if (state is not { Mode: LayoutMode.Place or LayoutMode.Rotate } || state.Value.ActiveItem == 0) return false;

        // SAFETY: ActiveItem was read this frame and checked non-zero; it points at a
        // SharedGroupLayoutInstance (0x1A0 bytes, ClientStructs), so +0x50..+0x5C is inside it
        // and is the Transform.Translation Vector3 (offset source above).
        *(Vector3*)(state.Value.ActiveItem + ItemPositionOffset) = pos;
        return true;
    }

    public void Dispose()
    {
        placeItem = null;
        selectItem = null;
    }
}
