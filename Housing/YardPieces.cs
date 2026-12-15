using System.Collections.Generic;
using System.Numerics;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;

namespace XivHubPluginKit.Housing;

/// <summary>
/// The yard of the plot the player stands on: each outdoor piece's furnishing row, position, rotation
/// and dye, and the house's exterior parts. A plot's yard pieces live in the ward's furniture table
/// at indices the game's own <c>GetYardIndex(plot, slot)</c> gives (ReMakePlace 7.5.1 hooks it with
/// this signature); that table is loaded for any visitor, so no owner containers are needed.
/// Framework thread only.
/// </summary>
public sealed unsafe class YardPieces
{
    private const string GetYardIndexSignature = "E8 ?? ?? ?? ?? 44 0F B7 D8";
    // Yard slots a plot can hold: two containers of 40 in ReMakePlace's exterior read.
    private const int SlotsPerPlot = 80;

    private readonly delegate* unmanaged<byte, ushort, ushort> getYardIndex;

    public bool Resolved => getYardIndex != null;

    public YardPieces(ISigScanner sigScanner, IPluginLog log)
    {
        if (sigScanner.TryScanText(GetYardIndexSignature, out var address))
            getYardIndex = (delegate* unmanaged<byte, ushort, ushort>)address;
        else
            log.Warning("GetYardIndex signature not found; yards can't be read.");
    }

    /// <summary>One yard piece: its row in the furnishing sheets (<see cref="Row"/>), where it stands, its rotation, its dye.</summary>
    public readonly record struct YardPiece(uint Row, Vector3 Position, float Rotation, byte Stain);

    /// <summary>The plot (from 0) the player stands on outside, or null on the streets or indoors.</summary>
    public static int? CurrentPlot()
    {
        var housing = HousingManager.Instance();
        if (housing == null || !housing->IsOutside()) return null;
        var plot = housing->GetCurrentPlot();
        return plot >= 0 ? plot : null;
    }

    /// <summary>
    /// The yard pieces of <paramref name="plot"/>. <see cref="YardPiece.Row"/> is the furnishing id with
    /// both sheet prefixes tried by the caller: the table stores it without the 0x20000 (yard) or
    /// 0x30000 (indoor) block a sheet row carries.
    /// </summary>
    public List<YardPiece> Read(int plot)
    {
        var found = new List<YardPiece>();
        var call = getYardIndex;
        var housing = HousingManager.Instance();
        if (call == null || housing == null || !housing->IsOutside()) return found;
        var manager = housing->GetFurnitureManager();
        if (manager == null) return found;

        var table = manager->FurnitureMemory;
        var seen = new HashSet<ushort>();
        for (ushort slot = 0; slot < SlotsPerPlot; slot++)
        {
            // SAFETY: call was resolved from a unique signature and is the game's GetYardIndex(plot, slot),
            // a pure index computation ReMakePlace calls the same way; plot is 0-59 from GetCurrentPlot.
            var index = call((byte)plot, slot);
            if (index >= table.Length || !seen.Add(index)) continue;
            ref var entry = ref table[index];
            if (entry.Id == 0) continue;
            found.Add(new YardPiece(entry.Id & 0xFFFF, entry.Position, entry.Rotation, entry.Stain));
        }
        return found;
    }

    /// <summary>The house size on <paramref name="plot"/> ("Small", "Medium", "Large"), null when unknown.</summary>
    public static string? PlotSize(int plot)
    {
        var world = LayoutWorld.Instance();
        if (world == null || world->ActiveLayout == null || world->ActiveLayout->OutdoorExteriorData == null) return null;
        if (plot is < 0 or >= 60) return null;
        // SAFETY: both pointers were null-checked this frame; plot is inside the 60-plot array.
        return world->ActiveLayout->OutdoorExteriorData->Plots[plot].Size.ToString();
    }

    /// <summary>The house's exterior parts on <paramref name="plot"/> (roof, walls, windows, door, roof and wall decor, placard, fence) as HousingExterior keys, 0 for none.</summary>
    public static int[] Exterior(int plot)
    {
        var world = LayoutWorld.Instance();
        if (world == null || world->ActiveLayout == null || world->ActiveLayout->OutdoorExteriorData == null) return [];
        if (plot is < 0 or >= 60) return [];
        // SAFETY: both pointers were null-checked this frame; plot is inside the 60-plot array.
        ref var data = ref world->ActiveLayout->OutdoorExteriorData->Plots[plot];
        var parts = new int[8];
        for (var i = 0; i < parts.Length; i++) parts[i] = data.HousingExteriorIds[i];
        return parts;
    }
}
