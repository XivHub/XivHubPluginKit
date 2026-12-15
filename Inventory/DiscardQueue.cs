using System;
using System.Collections.Generic;
using ECommons;
using ECommons.DalamudServices;
using ECommons.UIHelpers.AddonMasterImplementations;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace XivHubPluginKit.Inventory;

/// <summary>One slot a <see cref="DiscardQueue"/> destroys whole: what it must still hold when its turn comes.</summary>
public sealed record DiscardTarget(InventoryType Container, int Slot, uint ItemId, int Quantity, string Name);

/// <summary>
/// Frame-driven executor for item destruction. Each slot goes through the game's own discard flow:
/// <see cref="AgentInventoryContext.DiscardItem"/> raises the native "Discard?" confirmation, the
/// queue waits for that specific dialog, clicks Yes, then verifies the slot actually emptied before
/// moving on. Nothing is destroyed without the game's own dialog having been raised and answered.
///
/// The slot is re-read live immediately before every discard and must still hold the item id and
/// quantity the plan was built from; anything else is skipped rather than discarded, so a stale
/// plan can never destroy whatever moved into that slot, or a stack that grew, in the meantime.
/// The plugin's <c>refuse</c> policy is asked on the same frame, before each discard.
///
/// Call <see cref="Tick"/> from the framework update. Needs ECommons and <c>KitServices.Init</c>.
/// </summary>
public sealed unsafe class DiscardQueue(Func<DiscardTarget, string?> refuse, Func<int> confirmDelayMs, string chatName)
{
    /// <summary>
    /// Substrings of the native discard confirmation across the client languages, matched against the
    /// dialog's prompt so an unrelated Yes/No (a trade, a quest) is never answered by this queue.
    /// </summary>
    private static readonly string[] DiscardPrompts =
    [
        "Discard",
        "を捨てます。",
        "wegwerfen",
        "Jeter",
        "确定要舍弃",
        "確定要捨棄",
    ];

    private const int DialogTimeoutMs = 5000;
    private const int MinVerifyDelayMs = 400;
    private const int MaxConfirmRetries = 3;
    // The slot can empty a little after the dialog closes; how long after Yes it may take.
    private const int EmptyTimeoutMs = 2500;

    private enum Step
    {
        Idle,
        WaitDialog,
        Cooldown,
    }

    private readonly Queue<DiscardTarget> queue = new();
    private readonly List<string> problems = [];
    private Step step = Step.Idle;
    private long stepStartedMs;
    private int confirmRetries;

    /// <summary>Slots not yet processed this run.</summary>
    public int Pending => queue.Count;

    /// <summary>Slots confirmed emptied this run.</summary>
    public int Done { get; private set; }

    /// <summary>Units in the slots confirmed emptied this run.</summary>
    public int DoneUnits { get; private set; }

    /// <summary>Slots whose discard was issued but never confirmed gone.</summary>
    public int Failed { get; private set; }

    /// <summary>Slots that no longer held what was planned, or that the policy refused, when their turn came.</summary>
    public int Skipped { get; private set; }

    /// <summary>One line per failed or skipped slot this run.</summary>
    public IReadOnlyList<string> Problems => problems;

    /// <summary>The slot currently being processed, null when idle.</summary>
    public DiscardTarget? Current { get; private set; }

    /// <summary>True while there are slots to process or one is in flight.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Resets all run state and loads <paramref name="targets"/> as the new work set.</summary>
    public void Enqueue(IEnumerable<DiscardTarget> targets)
    {
        queue.Clear();
        foreach (var target in targets)
            queue.Enqueue(target);
        problems.Clear();
        Done = 0;
        DoneUnits = 0;
        Failed = 0;
        Skipped = 0;
        Current = null;
        step = Step.Idle;
        confirmRetries = 0;
        IsRunning = true;
    }

    /// <summary>
    /// Advances the state machine by one frame. Returns false once the queue has drained and the run
    /// is over, true while work remains (including while merely waiting on a dialog).
    /// </summary>
    public bool Tick()
    {
        if (!IsRunning)
            return false;

        if (!GenericHelpers.IsScreenReady())
            return true;

        return step switch
        {
            Step.WaitDialog => TickWaitDialog(),
            Step.Cooldown => TickCooldown(),
            _ => TickIdle(),
        };
    }

    /// <summary>Hard-stops the run: clears the queue and leaves any open dialog for the player.</summary>
    public void Abort()
    {
        queue.Clear();
        IsRunning = false;
        Current = null;
        step = Step.Idle;
        confirmRetries = 0;
    }

    private bool TickIdle()
    {
        if (queue.Count == 0)
        {
            IsRunning = false;
            Current = null;
            return false;
        }

        // A dialog standing open before we issue anything is someone else's; answering it would be
        // answering a prompt we did not raise.
        if (FindDiscardDialog() != null)
        {
            KitServices.Chat.Print($"{chatName} A discard confirmation is already open; stopped.");
            problems.Add("A discard confirmation was already open; stopped.");
            Abort();
            return false;
        }

        var target = queue.Dequeue();
        Current = target;

        // Asked here and not only at plan time: nothing reaches the game's discard call without
        // passing the plugin's rules on the same frame it is issued.
        if (refuse(target) is { } reason)
        {
            KitServices.Log.Warning($"{KitServices.LogPrefix} Refusing to discard {target.Name}: {reason}");
            problems.Add($"{target.Name}: {reason}");
            Skipped++;
            return true;
        }

        var slot = LiveSlot(target);
        if (slot == null)
        {
            problems.Add($"{target.Name}: no longer in that slot.");
            Skipped++;
            return true;
        }

        // SAFETY: slot points into a loaded container's item array (LiveSlot checked it on this
        // frame), and DiscardItem only raises the confirmation dialog for it.
        AgentInventoryContext.Instance()->DiscardItem(slot, target.Container, target.Slot, 0);
        step = Step.WaitDialog;
        stepStartedMs = Environment.TickCount64;
        confirmRetries = 0;
        return true;
    }

    private bool TickWaitDialog()
    {
        var dialog = FindDiscardDialog();
        if (dialog != null)
        {
            dialog.Yes();
            step = Step.Cooldown;
            stepStartedMs = Environment.TickCount64;
            return true;
        }

        if (Environment.TickCount64 - stepStartedMs > DialogTimeoutMs)
        {
            KitServices.Log.Warning($"{KitServices.LogPrefix} Discard confirmation never appeared for {Current?.Name}; skipping.");
            problems.Add($"{Current?.Name}: the discard confirmation never appeared.");
            Failed++;
            step = Step.Idle;
        }

        return true;
    }

    private bool TickCooldown()
    {
        var delay = Math.Max(MinVerifyDelayMs, confirmDelayMs());
        if (Environment.TickCount64 - stepStartedMs < delay)
            return true;

        // The click can land while the dialog is still animating in, in which case it is ignored and
        // the dialog is still standing; re-click rather than counting the slot as failed.
        var dialog = FindDiscardDialog();
        if (dialog != null)
        {
            if (++confirmRetries > MaxConfirmRetries)
            {
                KitServices.Log.Warning($"{KitServices.LogPrefix} Discard confirmation for {Current?.Name} would not close; skipping.");
                problems.Add($"{Current?.Name}: the discard confirmation would not close.");
                Failed++;
                step = Step.Idle;
                return true;
            }

            dialog.Yes();
            stepStartedMs = Environment.TickCount64;
            return true;
        }

        if (Current != null && SlotHolds(Current.Container, Current.Slot, Current.ItemId) == false)
        {
            Done++;
            DoneUnits += Current.Quantity;
        }
        else if (Environment.TickCount64 - stepStartedMs < EmptyTimeoutMs)
        {
            return true;
        }
        else
        {
            problems.Add($"{Current?.Name}: still in its slot after Yes.");
            Failed++;
        }

        step = Step.Idle;
        confirmRetries = 0;
        return true;
    }

    /// <summary>
    /// The live game slot backing <paramref name="target"/>, or null if that slot no longer holds the
    /// same item id and quantity (moved, already destroyed, replaced or grown).
    /// </summary>
    private static FFXIVClientStructs.FFXIV.Client.Game.InventoryItem* LiveSlot(DiscardTarget target)
    {
        var manager = InventoryManager.Instance();
        if (manager == null)
            return null;

        // SAFETY: manager is non-null; GetInventorySlot returns null for a container or index it doesn't hold.
        var slot = manager->GetInventorySlot(target.Container, target.Slot);
        return slot != null && slot->ItemId == target.ItemId && slot->Quantity == target.Quantity ? slot : null;
    }

    /// <summary>Whether the slot holds <paramref name="itemId"/> now; null when it can't be read.</summary>
    private static bool? SlotHolds(InventoryType container, int index, uint itemId)
    {
        var manager = InventoryManager.Instance();
        if (manager == null)
            return null;

        // SAFETY: as in LiveSlot.
        var slot = manager->GetInventorySlot(container, index);
        return slot != null && slot->ItemId == itemId;
    }

    /// <summary>
    /// The first ready <c>SelectYesno</c> whose prompt reads as a discard confirmation, or null when
    /// no such dialog is open. Indices are 1-based and contiguous, so the first missing one ends the
    /// scan.
    /// </summary>
    private static AddonMaster.SelectYesno? FindDiscardDialog()
    {
        for (var i = 1; i < 8; i++)
        {
            var addon = Svc.GameGui.GetAddonByName<AtkUnitBase>("SelectYesno", i);
            if (addon == null)
                return null;
            if (!GenericHelpers.IsAddonReady(addon))
                continue;

            var master = new AddonMaster.SelectYesno(addon);
            string prompt;
            try
            {
                prompt = master.Text;
            }
            catch (Exception ex)
            {
                KitServices.Log.Debug(ex, "Could not read SelectYesno prompt");
                continue;
            }

            foreach (var needle in DiscardPrompts)
            {
                if (prompt.Contains(needle, StringComparison.OrdinalIgnoreCase))
                    return master;
            }
        }

        return null;
    }
}
