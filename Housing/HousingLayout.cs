using FFXIVClientStructs.FFXIV.Client.LayoutEngine;

namespace XivHubPluginKit.Housing;

/// <summary>Housing layout tool mode; values match ReMakePlace 7.5.1 <c>Objects/Structs.cs</c> <c>HousingLayoutMode</c>.</summary>
public enum LayoutMode
{
    None,
    Move,
    Rotate,
    Store,
    Place,
    FurnishingColor,
    Remove,
}

/// <summary>Selection state of the layout tool's item; values match ReMakePlace 7.5.1 <c>ItemState</c>.</summary>
public enum ItemState
{
    None,
    Hover,
    SoftSelect,
    Active,
}

public readonly record struct LayoutState(LayoutMode Mode, ItemState State, nint ActiveItem);

/// <summary>
/// Reads the housing layout struct the game keeps at <c>LayoutWorld + 0x40</c>: ReMakePlace
/// 7.5.1 <c>Objects/Structs.cs</c> <c>HousingStructure</c> (<c>+0x0</c> Mode, <c>+0x8</c> State,
/// <c>+0x18</c> ActiveItem). Against the 2026.09.15 game binary, <c>LayoutWorld.Instance()</c> is
/// the static ReMakePlace's signature loads, and the game itself reads <c>[LayoutWorld+0x40]</c>
/// as a pointer; a capture build read these three fields live and they tracked every mode
/// change. The pointer is null outside the layout tool's lifetime, so every read rechecks it.
/// Framework thread only; never keep the returned pointer past the current frame.
/// </summary>
public static unsafe class HousingLayout
{
    private const int HousingStructOffset = 0x40;
    private const int ModeOffset = 0x0;
    private const int StateOffset = 0x8;
    private const int ActiveItemOffset = 0x18;

    /// <summary>The housing layout struct, or null when there is no layout world or no struct.</summary>
    public static byte* StructPtr()
    {
        var world = LayoutWorld.Instance();
        if (world == null) return null;

        // SAFETY: world is non-null and LayoutWorld is 0x240 bytes (ClientStructs); +0x40 holds a
        // pointer the game itself dereferences (2026.09.15 binary, e.g. 0x1406f4733).
        return *(byte**)((byte*)world + HousingStructOffset);
    }

    /// <summary>The current layout mode, item state and active item; null when the struct is absent.</summary>
    public static LayoutState? Read()
    {
        var housing = StructPtr();
        if (housing == null) return null;

        // SAFETY: housing is non-null; +0x0, +0x8 and +0x18 lie inside ReMakePlace's
        // HousingStructure (which declares fields up to +0xB8) and are plain int/pointer fields.
        var mode = *(int*)(housing + ModeOffset);
        var state = *(int*)(housing + StateOffset);
        var active = *(nint*)(housing + ActiveItemOffset);

        return new LayoutState((LayoutMode)mode, (ItemState)state, active);
    }
}
