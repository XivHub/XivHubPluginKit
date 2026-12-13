using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// Draw-list primitives the components are built from. ImGui has no blur and no soft shadow, so
    /// both are stacked translucent rounded rects; a gradient cannot take rounded corners, so the
    /// fade is a plain rect laid over a known background.
    /// </summary>
    public static class Draw
    {
        /// <summary>A soft drop shadow under a raised surface: five layers, each a little wider and fainter.</summary>
        public static void Shadow(ImDrawListPtr draw, Vector2 min, Vector2 max, float rounding, float strength = 1f)
        {
            var reach = new Vector2(Px(12f));
            if (!ImGui.IsRectVisible(min - reach, max + reach))
                return;

            const int layers = 5;
            float offsetY = Px(1.5f + 1.5f * strength);
            uint colour = U32(new Vector4(0f, 0f, 0f, 0.05f * strength));
            for (int i = layers; i >= 1; i--)
            {
                float spread = Px(1.5f) * i;
                draw.AddRectFilled(min + new Vector2(-spread, offsetY - spread), max + new Vector2(spread, offsetY + spread),
                    colour, rounding + spread);
            }
        }

        /// <summary>A coloured halo around a rect, fading outward over <paramref name="reach"/> pixels.</summary>
        public static void Glow(ImDrawListPtr draw, Vector2 min, Vector2 max, float rounding, Vector4 colour, float reach, float strength = 1f)
        {
            if (strength < 0.01f)
                return;
            const int layers = 6;
            for (int i = layers; i >= 1; i--)
            {
                float spread = reach * i / layers;
                float a = colour.W * strength * 0.22f * (1f - (float)(i - 1) / layers);
                draw.AddRect(min - new Vector2(spread), max + new Vector2(spread), U32(Alpha(colour, a)),
                    rounding + spread, ImDrawFlags.None, reach / layers + 1f);
            }
        }

        /// <summary>A 1 px light line just inside the top edge of a raised surface.</summary>
        public static void TopHighlight(ImDrawListPtr draw, Vector2 min, Vector2 max, float rounding, float alpha = 0.05f)
        {
            float inset = MathF.Max(rounding, Px(4f));
            draw.AddRectFilled(new Vector2(min.X + inset, min.Y + 1f), new Vector2(max.X - inset, min.Y + 2f),
                U32(new Vector4(1f, 1f, 1f, alpha)));
        }

        /// <summary>The ring around a hand-drawn widget that has keyboard or gamepad focus.</summary>
        public static void FocusRing(Vector2 min, Vector2 max, float rounding)
        {
            var grow = new Vector2(Px(2f));
            ImGui.GetWindowDrawList().AddRect(min - grow, max + grow, U32(Palette.Focus), rounding + Px(2f), ImDrawFlags.None, Px(2f));
        }

        /// <summary>
        /// Fades whatever is drawn in [min, max] into <paramref name="background"/> over its last
        /// <paramref name="width"/> pixels. Used for text that does not fit: the game font draws "…"
        /// as three spaced dots, so the kit never truncates with one.
        /// </summary>
        public static void FadeRight(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 background, float width)
        {
            var from = new Vector2(MathF.Max(min.X, max.X - width), min.Y);
            uint clear = U32(Alpha(background, 0f));
            uint solid = U32(background);
            draw.AddRectFilledMultiColor(from, max, clear, solid, solid, clear);
        }

        /// <summary>A horizontal two-colour gradient pill: two end caps and a gradient rect between them.</summary>
        public static void GradientPill(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 left, Vector4 right)
        {
            float r = (max.Y - min.Y) / 2f;
            float cy = min.Y + r;
            draw.AddCircleFilled(new Vector2(min.X + r, cy), r, U32(left));
            draw.AddCircleFilled(new Vector2(max.X - r, cy), r, U32(right));
            draw.AddRectFilledMultiColor(new Vector2(min.X + r, min.Y), new Vector2(max.X - r, max.Y),
                U32(left), U32(right), U32(right), U32(left));
        }

        /// <summary>
        /// The XivHub mark (xivhub.net's <c>logo-icon.svg</c>): a gold disc with a crystal and its orbit cut out
        /// of it, the orbit's near side passing in front of the crystal. Drawn in the SVG's own 100-unit
        /// coordinates. The cut-outs are painted in <paramref name="ground"/>, the colour under the mark: a draw
        /// list has no masks.
        /// </summary>
        public static void Mark(ImDrawListPtr draw, Vector2 centre, float diameter, Vector4 ground)
        {
            float k = diameter / 94f;
            uint gold = U32(Palette.Gold), hole = U32(ground with { W = 1f });
            draw.AddCircleFilled(centre, 47f * k, gold, 48);

            // The orbit, a band between two ellipses tilted 10 degrees: thinner on the far side (top) than the near.
            Orbit(draw, centre, k, 36f, 9f, 13.5f, hole);
            Orbit(draw, centre, k, 36f, 7f, 9f, gold);

            // The crystal
            Span<Vector2> crystal = [new(50, 17), new(62, 36), new(62, 64), new(50, 83), new(38, 64), new(38, 36)];
            foreach (var p in crystal)
                draw.PathLineTo(centre + (p - new Vector2(50f)) * k);
            draw.PathFillConvex(hole);

            // The orbit's near side across the crystal, inset by the SVG's 2.6-unit stroke so a gap rings it
            draw.PushClipRect(centre + new Vector2(-12f, -33f) * k, centre + new Vector2(12f, 33f) * k, true);
            Orbit(draw, centre, k, 34.7f, 0f, 12.2f, gold);
            Orbit(draw, centre, k, 34.7f, 0f, 10.3f, hole);
            draw.PopClipRect();
        }

        /// <summary>
        /// A filled ellipse of half-width <paramref name="rx"/> whose top half has half-height <paramref name="top"/>
        /// and bottom half <paramref name="bottom"/>, tilted -10 degrees about <paramref name="centre"/>; a half
        /// of height 0 leaves only the other.
        /// </summary>
        private static void Orbit(ImDrawListPtr draw, Vector2 centre, float k, float rx, float top, float bottom, uint colour)
        {
            const int steps = 40;
            float cos = MathF.Cos(-10f * MathF.PI / 180f), sin = MathF.Sin(-10f * MathF.PI / 180f);
            for (int i = 0; i < steps; i++)
            {
                float a = i * MathF.Tau / steps;
                float x = rx * MathF.Cos(a);
                float s = MathF.Sin(a);
                float y = (s < 0f ? top : bottom) * s;
                draw.PathLineTo(centre + new Vector2(x * cos - y * sin, x * sin + y * cos) * k);
            }
            draw.PathFillConvex(colour);
        }

        /// <summary>A FontAwesome glyph centred in [min, max].</summary>
        public static void Icon(ImDrawListPtr draw, Dalamud.Interface.FontAwesomeIcon icon, Vector2 min, Vector2 max, Vector4 colour)
        {
            string glyph = icon.ToIconString();
            using (Dalamud.Interface.Utility.Raii.ImRaii.PushFont(Dalamud.Interface.UiBuilder.IconFont))
            {
                var size = ImGui.CalcTextSize(glyph);
                draw.AddText(min + (max - min - size) / 2f, U32(colour), glyph);
            }
        }

        /// <summary>
        /// A small count in a pill whose left edge is at <paramref name="min"/>.X, vertically centred on a
        /// line of text starting at <paramref name="min"/>.Y. Returns its width, for laying out what follows.
        /// </summary>
        public static float CountPill(ImDrawListPtr draw, Vector2 min, int count)
        {
            string text = count.ToString();
            var size = ImGui.CalcTextSize(text);
            var max = min + new Vector2(size.X + Px(12f), size.Y);
            draw.AddRectFilled(min, max, U32(Palette.Line), size.Y / 2f);
            draw.AddText(min + new Vector2(Px(6f), 0f), U32(Palette.Text), text);
            return max.X - min.X;
        }

        /// <summary>The width <see cref="CountPill"/> takes for <paramref name="count"/>.</summary>
        public static float CountPillWidth(int count) => ImGui.CalcTextSize(count.ToString()).X + Px(12f);
    }
}
