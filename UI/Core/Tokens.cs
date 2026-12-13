using System;
using Dalamud.Bindings.ImGui;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>How tightly the library lays out: gaps, padding and row heights. Shared by every XivHub plugin.</summary>
    /// <remarks>Saved by name in ui.json, so a release build that renames members must keep its values.</remarks>
    [Serializable]
    public enum Density
    {
        /// <summary>Full spacing; 40 px two-line and 32 px one-line table rows.</summary>
        Comfortable,
        /// <summary>Gaps at 70%, rows at 85%.</summary>
        Compact,
        /// <summary>Gaps at half, rows at 72%, for data-heavy windows.</summary>
        Dense,
    }

    /// <summary>The density in effect.</summary>
    public static Density CurrentDensity => _store?.Settings.Density ?? Density.Comfortable;

    private static float SpaceScale => CurrentDensity switch
    {
        Density.Compact => 0.7f,
        Density.Dense => 0.5f,
        _ => 1f,
    };

    private static float RowScale => CurrentDensity switch
    {
        Density.Compact => 0.85f,
        Density.Dense => 0.72f,
        _ => 1f,
    };

    /// <summary>Gaps and padding in screen pixels, shrunk by density. Use these, never a literal.</summary>
    public static class Space
    {
        public static float Xs => Px(4f * SpaceScale);
        public static float Sm => Px(8f * SpaceScale);
        public static float Md => Px(12f * SpaceScale);
        public static float Lg => Px(16f * SpaceScale);
        public static float Xl => Px(24f * SpaceScale);
    }

    /// <summary>Corner radii in screen pixels. Buttons, chips, badges and switches are pills; fields use Md; cards Lg.</summary>
    public static class Radius
    {
        public static float Sm => Px(4f);
        public static float Md => Px(8f);
        public static float Lg => Px(12f);
    }

    /// <summary>
    /// A hand-drawn row height in screen pixels: <paramref name="comfortable"/> shrunk by density, never
    /// shorter than <paramref name="lines"/> lines of text with a little room.
    /// </summary>
    public static float RowHeight(float comfortable, int lines = 1)
    {
        float fit = ImGui.GetTextLineHeight() * lines + Px(2f) * (lines - 1) + Px(6f);
        return MathF.Max(Px(comfortable) * RowScale, fit);
    }
}
