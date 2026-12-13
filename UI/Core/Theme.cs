using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// Dresses ImGui's own widgets (inputs, combos, sliders, checkboxes, scrollbars, popups, tooltips)
    /// in the palette, so the parts of a window the library does not draw itself match the parts it
    /// does. Wrap the plugin's whole <c>WindowSystem.Draw()</c> once:
    /// <c>Hub.Theme.Push(); try { windows.Draw(); } finally { Hub.Theme.Pop(); }</c>.
    /// </summary>
    public static class Theme
    {
        /// <summary>Whether ImGui's widgets take the theme. Off leaves them in the user's Dalamud style.</summary>
        public static bool Enabled => _store?.Settings.Enabled ?? true;

        private static int _colors;
        private static int _vars;
        private static bool _pushed;

        /// <summary>ImGui colour slot to palette colour and alpha. Read by <see cref="Push"/> each frame.</summary>
        private static readonly (ImGuiCol Slot, string Colour, float Alpha)[] _colorTable =
        [
            (ImGuiCol.Text, "Text", 1f),
            (ImGuiCol.TextDisabled, "Placeholder", 1f),
            (ImGuiCol.WindowBg, "Window", 1f),
            (ImGuiCol.ChildBg, "Window", 0f),
            (ImGuiCol.PopupBg, "Raised", 0.98f),
            (ImGuiCol.Border, "Line", 1f),
            (ImGuiCol.BorderShadow, "Ground", 0f),
            (ImGuiCol.FrameBg, "Raised", 1f),
            (ImGuiCol.FrameBgHovered, "Hover", 1f),
            (ImGuiCol.FrameBgActive, "Active", 1f),
            (ImGuiCol.TitleBg, "Window", 1f),
            (ImGuiCol.TitleBgActive, "Sunken", 1f),
            (ImGuiCol.TitleBgCollapsed, "Window", 0.85f),
            (ImGuiCol.MenuBarBg, "Sunken", 1f),
            (ImGuiCol.ScrollbarBg, "Ground", 0f),
            (ImGuiCol.ScrollbarGrab, "Line", 1f),
            (ImGuiCol.ScrollbarGrabHovered, "LineStrong", 1f),
            (ImGuiCol.ScrollbarGrabActive, "Muted", 1f),
            (ImGuiCol.CheckMark, "Gold", 1f),
            (ImGuiCol.SliderGrab, "GoldBright", 1f),
            (ImGuiCol.SliderGrabActive, "Gold", 1f),
            (ImGuiCol.Button, "Raised", 1f),
            (ImGuiCol.ButtonHovered, "Hover", 1f),
            (ImGuiCol.ButtonActive, "Active", 1f),
            (ImGuiCol.Header, "Text", 0.06f),
            (ImGuiCol.HeaderHovered, "Text", 0.08f),
            (ImGuiCol.HeaderActive, "Text", 0.11f),
            (ImGuiCol.Separator, "Line", 1f),
            (ImGuiCol.SeparatorHovered, "LineStrong", 1f),
            (ImGuiCol.SeparatorActive, "Gold", 1f),
            (ImGuiCol.ResizeGrip, "Ground", 0f),
            (ImGuiCol.ResizeGripHovered, "LineStrong", 1f),
            (ImGuiCol.ResizeGripActive, "Gold", 1f),
            (ImGuiCol.Tab, "Window", 0f),
            (ImGuiCol.TabHovered, "Text", 0.06f),
            (ImGuiCol.TabActive, "Text", 0.10f),
            (ImGuiCol.TabUnfocused, "Window", 0f),
            (ImGuiCol.TabUnfocusedActive, "Text", 0.06f),
            (ImGuiCol.TableHeaderBg, "Sunken", 1f),
            (ImGuiCol.TableBorderStrong, "Line", 1f),
            (ImGuiCol.TableBorderLight, "Line", 0.6f),
            (ImGuiCol.TableRowBg, "Ground", 0f),
            (ImGuiCol.TableRowBgAlt, "Text", 0.025f),
            (ImGuiCol.TextSelectedBg, "Gold", 0.30f),
            (ImGuiCol.DragDropTarget, "GoldBright", 1f),
            (ImGuiCol.NavHighlight, "Focus", 1f),
            (ImGuiCol.NavWindowingHighlight, "Gold", 0.35f),
            (ImGuiCol.NavWindowingDimBg, "Ground", 0.6f),
            (ImGuiCol.ModalWindowDimBg, "Ground", 0.7f),
            (ImGuiCol.PlotLines, "Muted", 1f),
            (ImGuiCol.PlotHistogram, "Gold", 1f),
        ];

        /// <summary>
        /// Push the theme. Pushes are counted, not assumed: ImGui's style stack is shared by every
        /// plugin, and a pop count that disagrees with the push count corrupts all of them.
        /// </summary>
        public static void Push()
        {
            if (_pushed)
                Pop();
            if (!Enabled)
                return;
            _pushed = true;

            float windowOpacity = Math.Clamp(_store?.Settings.WindowOpacity ?? 0.94f, 0.6f, 1f);
            foreach (var (slot, colour, alpha) in _colorTable)
            {
                var c = Palette.Get(colour);
                float a = slot == ImGuiCol.WindowBg ? windowOpacity : alpha;
                ImGui.PushStyleColor(slot, Alpha(c, c.W * a));
                _colors++;
            }

            // FontGlobalScale scales glyphs only; every size pushed here is multiplied by the UI scale
            // the way Dalamud's own windows do it
            Var(ImGuiStyleVar.WindowPadding, Px(12f, 12f));
            Var(ImGuiStyleVar.FramePadding, Px(10f, 5f * MathF.Max(SpaceScale, 0.6f)));
            Var(ImGuiStyleVar.CellPadding, Px(8f, 6f * SpaceScale));
            Var(ImGuiStyleVar.ItemSpacing, Px(8f * SpaceScale + 2f, 6f * SpaceScale + 1f));
            Var(ImGuiStyleVar.ItemInnerSpacing, Px(6f, 4f));
            Var(ImGuiStyleVar.WindowRounding, Px(10f));
            Var(ImGuiStyleVar.ChildRounding, Px(8f));
            Var(ImGuiStyleVar.FrameRounding, Px(6f));
            Var(ImGuiStyleVar.PopupRounding, Px(10f));
            Var(ImGuiStyleVar.ScrollbarRounding, Px(12f));
            Var(ImGuiStyleVar.GrabRounding, Px(6f));
            Var(ImGuiStyleVar.TabRounding, Px(6f));
            Var(ImGuiStyleVar.WindowBorderSize, 1f);
            Var(ImGuiStyleVar.ChildBorderSize, 1f);
            Var(ImGuiStyleVar.PopupBorderSize, 1f);
            Var(ImGuiStyleVar.FrameBorderSize, 1f);
            Var(ImGuiStyleVar.ScrollbarSize, Px(10f));
            Var(ImGuiStyleVar.GrabMinSize, Px(12f));
            Var(ImGuiStyleVar.IndentSpacing, Px(18f));
        }

        public static void Pop()
        {
            if (!_pushed)
                return;
            ImGui.PopStyleVar(_vars);
            ImGui.PopStyleColor(_colors);
            _vars = 0;
            _colors = 0;
            _pushed = false;
        }

        private static void Var(ImGuiStyleVar v, float value)
        {
            ImGui.PushStyleVar(v, value);
            _vars++;
        }

        private static void Var(ImGuiStyleVar v, Vector2 value)
        {
            ImGui.PushStyleVar(v, value);
            _vars++;
        }

        /// <summary>
        /// A window that needs the player now (their turn, a prompt waiting): a gold title bar and border
        /// whose strength follows <paramref name="pulse"/> (0 to 1; the caller animates it). Open it in
        /// <c>Window.PreDraw</c> and dispose in <c>PostDraw</c>, since ImGui draws both in <c>Begin</c>.
        /// </summary>
        public static IDisposable Attention(float pulse) => new AttentionScope(Math.Clamp(pulse, 0f, 1f));

        private sealed class AttentionScope : IDisposable
        {
            public AttentionScope(float pulse)
            {
                var title = Lerp(Palette.Sunken, Palette.GoldPressed, 0.35f + 0.25f * pulse);
                ImGui.PushStyleColor(ImGuiCol.TitleBg, title);
                ImGui.PushStyleColor(ImGuiCol.TitleBgActive, title);
                ImGui.PushStyleColor(ImGuiCol.TitleBgCollapsed, title);
                ImGui.PushStyleColor(ImGuiCol.Border, Alpha(Palette.GoldBright, 0.35f + 0.65f * pulse));
                ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f + 2f * pulse);
            }

            public void Dispose()
            {
                ImGui.PopStyleVar(1);
                ImGui.PopStyleColor(4);
            }
        }

        /// <summary>
        /// A faint warm edge around the current window while it has focus, drawn under every window so it
        /// never covers another; it says which window has the keyboard, nothing more, so it stays quiet.
        /// Call from the window's <c>Draw</c>.
        /// </summary>
        public static void FocusGlow()
        {
            if (!Enabled)
                return;
            bool focused = ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows);
            float t = Anim.Ease(ImGui.GetID("##hubglow"), focused ? 1f : 0f, 10f);
            if (t < 0.01f)
                return;
            var min = ImGui.GetWindowPos();
            var max = min + ImGui.GetWindowSize();
            Draw.Glow(ImGui.GetBackgroundDrawList(), min, max, ImGui.GetStyle().WindowRounding, Palette.Gold, Px(10f), t * 0.3f);
        }
    }
}
