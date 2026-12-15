using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;

namespace XivHubPluginKit.Housing;

/// <summary>
/// The fixtures a house interior is built from: per floor, its walls, windows, door, flooring and
/// light, read from the active layout's <c>IndoorAreaLayoutData</c> (ClientStructs). Each is a key
/// that an item's <c>AdditionalData</c> names (items in search categories 65 and 66, as ReMakePlace
/// 7.5.1 <c>HousingData</c> maps them). The game loads them for any visitor. Framework thread only.
/// </summary>
public static unsafe class HouseFixtures
{
    /// <summary>One interior fixture: which floor (0 ground, 1 upper, 2 basement), which part, and its key.</summary>
    public readonly record struct Fixture(int Floor, FixturePart Part, int Key);

    public enum FixturePart
    {
        Walls,
        Windows,
        Door,
        Flooring,
        Light,
    }

    /// <summary>The interior's fixtures now; empty outside a house or before its layout has loaded.</summary>
    public static List<Fixture> Interior()
    {
        var found = new List<Fixture>();
        var world = LayoutWorld.Instance();
        if (world == null || world->ActiveLayout == null) return found;
        // SAFETY: ActiveLayout was null-checked; IndoorAreaData is a pointer field of it, checked before use.
        var area = world->ActiveLayout->IndoorAreaData;
        if (area == null) return found;

        // SAFETY: area is the loaded layout's indoor data; the three floors are value fields inside it.
        Add(found, 0, area->Floor0);
        Add(found, 1, area->Floor1);
        Add(found, 2, area->Floor2);
        return found;
    }

    /// <summary>The interior's light level, 0 to 1; null outside a house.</summary>
    public static float? LightLevel()
    {
        var world = LayoutWorld.Instance();
        if (world == null || world->ActiveLayout == null || world->ActiveLayout->IndoorAreaData == null) return null;
        // SAFETY: both pointers were null-checked above, this frame.
        return world->ActiveLayout->IndoorAreaData->LightLevel;
    }

    private static void Add(List<Fixture> found, int floor, IndoorFloorLayoutData parts)
    {
        int[] keys = [parts.Part0, parts.Part1, parts.Part2, parts.Part3, parts.Part4];
        for (var i = 0; i < keys.Length; i++)
            if (keys[i] > 0) found.Add(new Fixture(floor, (FixturePart)i, keys[i]));
    }
}
