using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Dalamud.Memory;
using Dalamud.Plugin.Services;
using ECommons.Reflection;

namespace XivHubPluginKit.Housing;

/// <summary>
/// ReMakePlace 7.5.1's "place anywhere" (<c>Memory.cs:38-40</c>, <c>SetPlaceAnywhere</c>): three
/// <c>mov byte ptr [reg+0x183], imm8</c> instructions in the housing layout code whose imm8 is 0
/// on disk. Writing 1 makes the game treat every spot as valid, so <c>PlaceItem</c> succeeds on
/// the first call and wall and table items go down anywhere (ffxiv-knowledge housing.md).
/// The 2026.09.15 binary has one hit per signature: sites 0x140730446, 0x1407310c0, 0x140730c6c.
/// <para>
/// ReMakePlace writes the same three bytes, so <see cref="Apply"/> records what is actually
/// there and <see cref="Restore"/> puts that back, and only where the byte still holds the 1
/// written here; a byte someone changed since belongs to them. Restore is idempotent and runs
/// from <see cref="Dispose"/>, so plugin unload never leaves the client patched.
/// Framework thread only.
/// </para>
/// </summary>
public sealed class PlaceAnywherePatch : IDisposable
{
    private const byte Patched = 1;
    private const string ReMakePlaceInternalName = "ReMakePlacePlugin";

    private const string SiteChangedReason =
        "The place-anywhere patch site changed; placing by code is off until the plugin is updated.";
    private const string ReMakePlaceApplyingReason =
        "ReMakePlace is applying a layout. Wait for it to finish, then try again.";
    private const string WriteFailedReason =
        "Couldn't change the place-anywhere setting. Check /xllog for the error.";

    private sealed class Site(string name, string signature, int offset)
    {
        public string Name { get; } = name;
        public string Signature { get; } = signature;
        public int Offset { get; } = offset;
        public nint Address { get; set; }
    }

    private readonly Site[] sites =
    [
        new("placeAnywhere", "C6 83 ?? ?? ?? ?? ?? 0F 29 44 24", 6),
        new("wallAnywhere", "48 85 C0 74 ?? C6 87 ?? ?? 00 00 00", 11),
        new("wallmountAnywhere", "C6 87 83 01 00 00 00 48 83 C4 ??", 6),
    ];

    // Byte found at each site when the patch went on; null once every site is back.
    private byte[]? originals;
    // True only after all three sites were written; a partial Apply stays false.
    private bool fullyApplied;
    private bool loggedApplyingLookupFailure;

    private readonly IPluginLog log;

    public PlaceAnywherePatch(ISigScanner sigScanner, IPluginLog log)
    {
        this.log = log;
        foreach (var site in sites)
        {
            if (sigScanner.TryScanText(site.Signature, out var address))
                site.Address = address + site.Offset;
            else
                log.Warning($"Place-anywhere signature {site.Name} not found; placing by code is off.");
        }
    }

    public bool Resolved => sites.All(s => s.Address != 0);
    public int ResolvedCount => sites.Count(s => s.Address != 0);
    public IReadOnlyList<string> MissingSites => sites.Where(s => s.Address == 0).Select(s => s.Name).ToList();

    /// <summary>
    /// Turns place-anywhere on. Returns null on success (including when already on) or the
    /// reason it refused; never throws. Writes nothing unless all three sites resolved and each
    /// holds 0 or 1, the only values ReMakePlace ever writes.
    /// </summary>
    public string? Apply()
    {
        if (fullyApplied) return null;
        if (!Resolved) return SiteChangedReason;
        if (originals != null)
        {
            Restore();
            if (originals != null) return WriteFailedReason;
        }
        if (ReMakePlaceIsApplying()) return ReMakePlaceApplyingReason;

        var found = new byte[sites.Length];
        for (var i = 0; i < sites.Length; i++)
        {
            found[i] = ReadByte(sites[i]);
            if (found[i] > 1)
            {
                log.Warning($"Place-anywhere site {sites[i].Name} holds 0x{found[i]:X2}; refusing to patch.");
                return SiteChangedReason;
            }
        }

        originals = found;
        for (var i = 0; i < sites.Length; i++)
        {
            if (WriteByte(sites[i], Patched)) continue;

            Restore();
            return WriteFailedReason;
        }
        fullyApplied = true;
        return null;
    }

    /// <summary>
    /// Puts back the bytes found by <see cref="Apply"/>. Safe to call any number of times; when a
    /// write fails the saved bytes are kept, so the next call (at the latest <see cref="Dispose"/>)
    /// tries again, and sites already restored are skipped because they match.
    /// </summary>
    public void Restore()
    {
        var saved = originals;
        if (saved == null) return;
        fullyApplied = false;

        var allRestored = true;
        for (var i = 0; i < sites.Length; i++)
        {
            var site = sites[i];
            var current = ReadByte(site);
            if (current == saved[i]) continue;
            if (current != Patched)
            {
                log.Information($"Place-anywhere site {site.Name} was changed to {current} by someone else; leaving it.");
                continue;
            }
            if (!WriteByte(site, saved[i])) allRestored = false;
        }
        if (allRestored) originals = null;
    }

    public void Dispose() => Restore();

    private static byte ReadByte(Site site)
    {
        // SAFETY: Address is a signature hit plus an offset inside the matched bytes, so it lies
        // in the game module's .text section, which is always mapped readable (PAGE_EXECUTE_READ).
        return MemoryHelper.ReadRaw(site.Address, 1)[0];
    }

    private bool WriteByte(Site site, byte value)
    {
        try
        {
            // SAFETY: Address is the imm8 of a mov instruction inside .text (see ReadByte); the
            // page is made writable for this one byte and its old protection put back. A single
            // byte store is atomic, so a framework-thread write never exposes a torn instruction.
            MemoryHelper.ChangePermission(site.Address, 1, MemoryProtection.ExecuteReadWrite, out var old);
            try
            {
                MemoryHelper.WriteRaw(site.Address, [value]);
            }
            finally
            {
                MemoryHelper.ChangePermission(site.Address, 1, old, out _);
            }
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, $"Writing {value} to place-anywhere site {site.Name} failed.");
            return false;
        }
    }

    /// <summary>
    /// ReMakePlace 7.5.1 sets the public static <c>ReMakePlacePlugin.CurrentlyPlacingItems</c> for
    /// the whole of an Apply and turns place-anywhere on and back off around it. Read by
    /// reflection once per <see cref="Apply"/>; a lookup failure counts as not applying.
    /// </summary>
    private bool ReMakePlaceIsApplying()
    {
        try
        {
            if (!DalamudReflector.TryGetDalamudPlugin(ReMakePlaceInternalName, out var instance, true, true))
                return false;

            var field = instance.GetType().GetField("CurrentlyPlacingItems", BindingFlags.Public | BindingFlags.Static);
            return field?.GetValue(null) is true;
        }
        catch (Exception ex)
        {
            if (!loggedApplyingLookupFailure)
            {
                loggedApplyingLookupFailure = true;
                log.Warning(ex, "Couldn't read ReMakePlace's apply state.");
            }
            return false;
        }
    }
}
