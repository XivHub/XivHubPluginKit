using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace XivHubPluginKit.Housing;

/// <summary>One placed piece: an id the caller can act on, its item and where it stands.</summary>
public readonly record struct PlacedSpot(int Id, uint ItemId, Vector3 Position);

/// <summary>
/// Finds the pieces that keep a placed piece from being removed, and where to set them down. The
/// game refuses to remove a piece with another furnishing placed on it (log message 3391) and
/// doesn't say which; a piece resting on it stands within its footprint and higher than its base.
/// </summary>
public static class Blockers
{
    /// <summary>
    /// How far from a refused piece's centre a piece on it can stand, in yalms: a large rug is
    /// about 4 by 4, so its corners are under 3 from its centre.
    /// </summary>
    public const float Reach = 3f;

    /// <summary>
    /// How much higher than the refused piece's base a piece on it stands. Pieces beside a rug
    /// stand on the floor at the rug's own height; pieces on it stand on its top.
    /// </summary>
    public const float Above = 0.005f;

    /// <summary>
    /// The pieces within <see cref="Reach"/> across of any copy of <paramref name="blockedItem"/>
    /// and higher than its base, nearest first; copies of the refused item itself are left out.
    /// </summary>
    public static List<PlacedSpot> Find(IReadOnlyList<PlacedSpot> pieces, uint blockedItem)
    {
        var copies = pieces.Where(p => p.ItemId == blockedItem).ToList();
        return pieces
            .Where(p => p.ItemId != blockedItem)
            .Select(p => (Piece: p, Near: copies
                .Where(c => p.Position.Y > c.Position.Y + Above)
                .Select(c => Across(p.Position, c.Position))
                .DefaultIfEmpty(float.MaxValue)
                .Min()))
            .Where(t => t.Near <= Reach)
            .OrderBy(t => t.Near)
            .Select(t => t.Piece)
            .ToList();
    }

    /// <summary>
    /// Where to set a blocker down: on the floor at <paramref name="floorY"/>, at
    /// <paramref name="player"/>'s spot when that is clear of every refused copy, else pushed out
    /// along the line from the nearest copy to the player until it is <see cref="Reach"/> plus half
    /// a yalm away. <paramref name="index"/> spreads several blockers half a yalm apart.
    /// </summary>
    public static Vector3 SetDownAt(IReadOnlyList<Vector3> refused, Vector3 player, float floorY, int index)
    {
        var spot = new Vector2(player.X, player.Z);
        foreach (var copy in refused.OrderBy(c => Across(c, player)))
        {
            var centre = new Vector2(copy.X, copy.Z);
            var away = spot - centre;
            if (away.Length() >= Reach + 0.5f) continue;
            var dir = away.LengthSquared() < 1e-6f ? Vector2.UnitX : Vector2.Normalize(away);
            spot = centre + dir * (Reach + 0.5f);
        }
        var side = new Vector2(0.5f * index, 0f);
        return new Vector3(spot.X + side.X, floorY, spot.Y + side.Y);
    }

    private static float Across(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
