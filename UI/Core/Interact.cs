using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// What happened to a hand-drawn widget this frame, and its eased states for drawing.
    /// <see cref="Clicked"/> and <see cref="Held"/> are false while the widget is disabled.
    /// </summary>
    public readonly record struct Hit(
        Vector2 Min, Vector2 Max,
        bool Clicked, bool Hovered, bool Held, bool Focused,
        float HoverT, float PressT)
    {
        public Vector2 Size => Max - Min;
    }

    /// <summary>
    /// The interaction every hand-drawn widget starts with: an invisible button of
    /// <paramref name="size"/> at the cursor, the hand cursor while it can be clicked, keyboard focus,
    /// and eased hover and press values keyed by <paramref name="id"/>. A widget then only draws.
    /// </summary>
    public static Hit Interact(string id, Vector2 size, bool enabled = true)
    {
        Place(size);
        var min = ImGui.GetCursorScreenPos();
        if (LayoutCheck)
            CheckUniqueId(id, min, size);
        bool clicked = ImGui.InvisibleButton(id, size) && enabled;
        bool hovered = ImGui.IsItemHovered();
        bool held = enabled && ImGui.IsItemActive();
        if (hovered && enabled)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        bool focused = ImGui.IsItemFocused() && ImGui.GetIO().NavVisible;
        float hoverT = Anim.ForItem(Anim.Hover, hovered && enabled);
        float pressT = Anim.ForItem(Anim.Press, held, 30f);
        return new Hit(min, min + size, clicked, hovered, held, focused, hoverT, pressT);
    }

    private static readonly HashSet<uint> _idsThisFrame = new();
    private static int _idsFrame = -1;

    /// <summary>
    /// Two widgets with the same id in one window act as one: the second never takes a click. This ImGui
    /// predates its own duplicate-id warning, so the layout check keeps one.
    /// </summary>
    private static void CheckUniqueId(string id, Vector2 min, Vector2 size)
    {
        int frame = ImGui.GetFrameCount();
        if (frame != _idsFrame)
        {
            _idsThisFrame.Clear();
            _idsFrame = frame;
        }
        if (!_idsThisFrame.Add(ImGui.GetID(id)))
            Flag(min, min + size, $"another widget in this window has the id \"{id}\", so this one cannot be clicked. "
                                  + "Give one a \"##suffix\" or wrap it in ImRaii.PushId.");
    }

    private static bool _flowPending;
    private static Vector2 _flowAfter;
    private static float _flowLineTop;

    /// <summary>
    /// Puts the next component on the same line as the last one if it fits in the window, and on a new
    /// line if not. Use it between components where <c>ImGui.SameLine</c> would run off a narrow window:
    /// <c>Hub.Primary("Run"); Hub.Next(); Hub.Secondary("Dry run");</c>.
    /// </summary>
    public static void Next(float spacing = -1f)
    {
        _flowPending = true;
        _flowAfter = ImGui.GetItemRectMax() + new Vector2(spacing >= 0f ? spacing : Space.Sm, 0f);
        _flowLineTop = ImGui.GetItemRectMin().Y;
    }

    /// <summary>
    /// Where every component starts: honours a pending <see cref="Next"/> by moving onto the last line
    /// when <paramref name="size"/> still fits, and otherwise leaves the cursor at the start of a new line.
    /// A component that does not go through <see cref="Interact"/> calls this before drawing.
    /// </summary>
    internal static void Place(Vector2 size)
    {
        if (!_flowPending)
            return;
        _flowPending = false;
        float right = ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X;
        if (_flowAfter.X + size.X <= right)
            ImGui.SetCursorScreenPos(new Vector2(_flowAfter.X, _flowLineTop));
    }

    /// <summary>Eases a "selected" flag for the item just submitted (call after <see cref="Interact"/>).</summary>
    public static float SelectedT(bool selected) => Anim.ForItem(Anim.Selected, selected);
}
