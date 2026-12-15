using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace XivHubPluginKit.Housing;

/// <summary>
/// Every piece placed in the house or on the plot the player is in, read from the housing object
/// manager: its item, where it stands, and its layout instance, which the layout tool's select call
/// takes (<see cref="HousingNative.SelectPlaced"/>). Framework thread only.
/// </summary>
public static unsafe class PlacedPieces
{
    // A housing object's layout instance pointer: ReMakePlace 7.5.1 Objects/Structs.cs
    // HousingGameObject.Item at +0x108, the struct whose +0x50 HousingNative writes positions to.
    private const int InstanceOffset = 0x108;
    // The piece's dye (Stain sheet row, 0 undyed): ReMakePlace 7.5.1 Objects/Structs.cs
    // HousingGameObject.color at +0x1B0, recorded into its layout files' "color".
    private const int StainOffset = 0x1B0;
    // What a picture frame, wall canvas or angler canvas shows: ReMakePlace 7.5.1 Objects/Structs.cs
    // HousingItemStruct.MaterialManager at +0xF8 of the layout instance, its MaterialSlot1 at +0xCC.
    // A VaseFlower sheet key; 0 for pieces without one.
    private const int MaterialManagerOffset = 0xF8;
    private const int MaterialSlotOffset = 0xCC;

    /// <summary>
    /// One placed piece: where it stands, its rotation about the vertical axis in radians
    /// (<c>GameObject.Rotation</c>), its dye, what it shows (<see cref="Material"/>, a VaseFlower key,
    /// 0 for none), and the handles to move it.
    /// </summary>
    public sealed record Piece(PlacedSpot Spot, float Rotation, byte Stain, nint Instance, nint Object, ushort Material = 0);

    /// <summary>The placed pieces now; empty outside a house or plot.</summary>
    public static List<Piece> Read()
    {
        var found = new List<Piece>();
        var housing = HousingManager.Instance();
        if (housing == null) return found;
        var furniture = housing->GetFurnitureManager();
        if (furniture == null) return found;

        var furnitureSheet = KitServices.DataManager.GetExcelSheet<Lumina.Excel.Sheets.HousingFurniture>();
        var yardSheet = KitServices.DataManager.GetExcelSheet<HousingYardObject>();
        ref var array = ref furniture->ObjectManager.ObjectArray;
        var count = array.ObjectCount;
        for (var i = 0; i < count && i < array.Objects.Length; i++)
        {
            // SAFETY: furniture is the game's live furniture manager (null-checked); Objects is its
            // fixed 600-slot array and i is bounded by both the declared count and the span.
            var obj = array.Objects[i].Value;
            if (obj == null) continue;

            // SAFETY: obj is a live housing GameObject; BaseId is the HousingFurniture (indoor) or
            // HousingYardObject (outdoor) row, as ReMakePlace reads it at +0x84.
            var row = obj->BaseId;
            var itemId = furnitureSheet.GetRowOrDefault(row)?.Item.RowId
                         ?? yardSheet.GetRowOrDefault(row)?.Item.RowId
                         ?? 0;
            if (itemId == 0) continue;

            // SAFETY: a housing GameObject is 0x1D0 bytes (HousingObjectArray.ObjectMemory stride),
            // so +0x108 is inside it; the pointer is checked non-zero before use.
            var instance = *(nint*)((byte*)obj + InstanceOffset);
            if (instance == 0) continue;
            // SAFETY: as above, +0x1B0 is inside the 0x1D0-byte housing GameObject.
            var stain = *((byte*)obj + StainOffset);
            // SAFETY: instance is a live SharedGroupLayoutInstance (0x1A0 bytes), so +0xF8 is inside it;
            // the material manager it points at is checked non-zero before +0xCC is read from it.
            var materials = *(nint*)((byte*)instance + MaterialManagerOffset);
            var material = materials != 0 ? *(ushort*)((byte*)materials + MaterialSlotOffset) : (ushort)0;
            found.Add(new Piece(new PlacedSpot(i, itemId, (Vector3)obj->Position), obj->Rotation, stain, instance, (nint)obj, material));
        }
        return found;
    }

    /// <summary>Where the piece at <paramref name="obj"/> stands now.</summary>
    public static Vector3 PositionOf(nint obj) =>
        // SAFETY: obj came from Read this run and housing objects live as long as the territory;
        // callers stop when the player leaves (the run's house checks).
        (Vector3)((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)obj)->Position;
}
