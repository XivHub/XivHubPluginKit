using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// Eased 0..1 values keyed by ImGui id, for hover, selection and focus transitions. Each frame a
    /// value covers a fixed share of the distance to its target, scaled by frame time, so the feel is
    /// the same at 30 and 240 fps.
    /// </summary>
    public static class Anim
    {
        private static readonly Dictionary<uint, float> _values = new();

        /// <summary>About 95% of the way after 170 ms.</summary>
        public const float DefaultRate = 18f;

        public const int Hover = 1, Selected = 2, Focus = 3, Press = 4;

        /// <summary>
        /// Moves the value for <paramref name="key"/> toward <paramref name="target"/> and returns it.
        /// A key seen for the first time starts at its target, so a widget that is already selected
        /// when a window opens does not animate in.
        /// </summary>
        public static float Ease(uint key, float target, float rate = DefaultRate)
        {
            if (!_values.TryGetValue(key, out float value))
            {
                _values[key] = target;
                return target;
            }

            value += (target - value) * Step(rate);
            if (MathF.Abs(target - value) < 0.005f)
                value = target;
            _values[key] = value;
            return value;
        }

        /// <summary>
        /// Eases a flag for the item just submitted, keyed by its ImGui id and a channel. Call it
        /// straight after the widget's <c>InvisibleButton</c>.
        /// </summary>
        public static float ForItem(int channel, bool on, float rate = DefaultRate)
            => Ease(unchecked(ImGuiP.GetItemID() * 31u + (uint)channel), on ? 1f : 0f, rate);

        /// <summary>The share of the remaining distance to cover this frame; frame time capped at 0.1 s.</summary>
        public static float Step(float rate)
            => 1f - MathF.Exp(-rate * MathF.Min(ImGui.GetIO().DeltaTime, 0.1f));
    }
}
