using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace XivHubPluginKit.Game;

/// <summary>
/// Talking to an NPC or using an object the way a click does: target it, then interact. One call
/// does one step, so the caller paces it; <c>InteractWithObject</c> toggles, and a second call while
/// the first one's window is still opening shuts it again. Judge success by the window the
/// interaction opens, not by the return value, which has read as success with nothing opened
/// (see <c>Shop/ShopBuyer.InteractWithVendor</c>). Framework thread.
/// </summary>
public static class ObjectInteract
{
    /// <summary>Targets <paramref name="obj"/> if it isn't already, otherwise interacts with it.
    /// Returns true when an interaction was sent.</summary>
    public static unsafe bool Step(IGameObject obj, ITargetManager targets)
    {
        if (!obj.IsTargetable) return false;
        if (targets.Target?.GameObjectId != obj.GameObjectId)
        {
            targets.Target = obj;
            return false;
        }
        var system = TargetSystem.Instance();
        if (system == null) return false;
        // SAFETY: Address is the live game object behind a Dalamud IGameObject from the object
        // table this frame; TargetSystem is the game's singleton, null-checked.
        system->InteractWithObject((GameObjectStruct*)obj.Address, false);
        return true;
    }
}
