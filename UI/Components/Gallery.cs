using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// Every component in its states, live, for checking the library in game at each density and UI
    /// scale. A plugin shows it from a developer command in a window of its own:
    /// <c>public override void Draw() => Hub.Gallery();</c>. Its state is kept here, not in the plugin.
    /// </summary>
    public static void Gallery() => GalleryState.Draw();

    private static partial class GalleryState
    {
        private static int _page;
        private static int _navPage = 2;
        private static int _segment;
        private static int _radio;
        private static int _filter;
        private static bool _switchOn = true, _switchOff, _check = true, _checkOff;
        private static string _search = string.Empty;
        private static string _text = string.Empty;
        private static int _number = 110;
        private static float _slider = 60f;
        private static int _combo;
        private static readonly HashSet<int> _selected = [0, 1];
        private static readonly string[] _pages = ["Patterns", "Controls", "Text", "Tables", "Layout", "Feedback", "Shell"];
        private static readonly string[] _comboItems = ["Skip the item", "Hold at the floor price", "Ask me each time"];

        private sealed record Item(string Name, string Note, string World, int Qty, int Unit, string Status, Tone Tone);

        private static readonly Item[] _items =
        [
            new("Rarefied Mythril Ingot", "HQ, 12 per craft", "Lich", 48, 1180, "Cheapest", Tone.Good),
            new("Grade 8 Tincture of Strength", "NQ", "Lich", 20, 4179, "Price rising", Tone.Warn),
            new("Cobalt Joint Plate", "NQ, needed by 2 crafts", "Lich", 18, 2299, "Cheapest", Tone.Good),
            new("Hingan Flooring", "Furnishing", "Odin", 2, 18500, "Board timed out", Tone.Bad),
            new("Ceremonial Oriental Bookshelf, Walnut Finish", "Furnishing, a long name that fades", "Odin", 1, 96000, "Cheapest", Tone.Good),
            new("Thavnairian Onion", "NQ", "Odin", 30, 177, "In your bags: 8", Tone.Info),
        ];

        public static void Draw()
        {
            PageHeader("Component gallery", "Every XivHub component in each state it can be in. Change density in the theme settings to check all three.");
            Tabs("gallery", _pages, ref _page);
            switch (_page)
            {
                case 0: Patterns(); break;
                case 1: Controls(); break;
                case 2: TextPage(); break;
                case 3: Tables(); break;
                case 4: LayoutPage(); break;
                case 5: FeedbackPage(); break;
                default: ShellPage(); break;
            }
        }

        private static void Controls()
        {
            using (var cols = Columns("controls", Track.Fr(1f, 320f), Track.Fr(1f, 320f)))
            {
                cols.Next();
                using (Card("actions"))
                {
                    Section("Actions");
                    using (var row = Row("live"))
                    {
                        using (row.Item()) Primary("Run all retainers");
                        using (row.Item()) Secondary("Dry run");
                        using (row.Item()) Quiet("Clear filters");
                        using (row.Item()) Danger("Delete plan");
                    }
                    using (var row = Row("off"))
                    {
                        using (row.Item()) Primary("Run all##off", enabled: false);
                        using (row.Item()) Secondary("Dry run##off", enabled: false);
                        using (row.Item()) SmallButton("Small");
                        using (row.Item()) IconButton("settings", FontAwesomeIcon.Cog, "Settings");
                    }
                    Hint("Tab through these to see the focus ring. Narrow the window: rows wrap, then these cards stack.");
                }

                cols.Next();
                using (Card("toggles"))
                {
                    Section("Choices");
                    using (var inner = Columns("choices", Track.Fr(1f, 150f), Track.Fr(1f, 150f)))
                    {
                        inner.Next();
                        using (Stack(Space.Sm))
                        {
                            Switch("Undercut by 1 gil", ref _switchOn);
                            Switch("Notify when done", ref _switchOff);
                            bool locked = true;
                            Switch("Locked on", ref locked, enabled: false);
                            Checkbox("HQ only", ref _check);
                            Checkbox("Include retainers", ref _checkOff);
                        }
                        inner.Next();
                        using (Stack(Space.Sm))
                        {
                            Caption("Below the floor");
                            for (int i = 0; i < 3; i++)
                            {
                                if (Radio(_comboItems[i] + "##radio", _radio == i))
                                    _radio = i;
                            }
                            Caption("View");
                            Segmented("view", ["Table", "Cards", "Chart"], ref _segment);
                        }
                    }
                }
            }

            ImGui.Dummy(new Vector2(0f, Space.Sm));
            using (Card("form"))
            {
                using (var bar = Row("formbar", Justify.Between))
                {
                    using (bar.Item())
                    {
                        using (Fonts.Title("Plan settings"))
                            ImGui.TextUnformatted("Plan settings");
                    }
                    using (bar.Item())
                    {
                        using var actions = Row("formactions");
                        using (actions.Item()) Quiet("Reset");
                        using (actions.Item()) Primary("Save plan");
                    }
                }
                Divider();
                using (var cols = Columns("formcols", Track.Fr(1f, 260f), Track.Fr(1f, 260f)))
                {
                    cols.Next();
                    Field("Plan name");
                    ImGui.InputTextWithHint("##name", "Weekly restock", ref _text, 64);
                    Field("Floor, % of vendor price", "Never list below this share of what an NPC pays.");
                    ImGui.InputInt("##floor", ref _number);
                    Hint("Prices under the floor are skipped.");
                    cols.Next();
                    Field("Share of stock to list");
                    Slider("##slider", ref _slider, 0f, 100f, "0", "%");
                    Field("Below the floor");
                    Select("##below", _comboItems, ref _combo);
                }
            }

            ImGui.Dummy(new Vector2(0f, Space.Sm));
            using (var bar = Row("filters", Justify.Between))
            {
                using (bar.Item())
                {
                    using var chips = Row("chips", gap: Space.Xs);
                    string[] labels = ["All", "Repriced", "Held", "Failed"];
                    for (int i = 0; i < labels.Length; i++)
                    {
                        using (chips.Item())
                        {
                            if (Chip(labels[i], _filter == i, i == 3 ? 2 : -1))
                                _filter = i;
                        }
                    }
                }
                using (bar.Item()) Search("##search", "Filter items", ref _search, Px(220f));
            }
        }

        private static void TextPage()
        {
            Section("Text and tones");
            Text("Body text wraps at the window edge, whatever its tone, so a long coloured sentence never runs off the side.");
            Text("Muted: captions, units and what a setting does.", Tone.Muted);
            Text("Good: 14 listings repriced.", Tone.Good);
            Text("Warn: dry run is off, prices will change.", Tone.Warn);
            Text("Bad: the market board timed out.", Tone.Bad);
            Text("Info: item 5057, an inert reference.", Tone.Info);
            Inline("Inline fragments ");
            ImGui.SameLine(0f, 0f);
            Inline("412,350 gil", Tone.Gold);
            ImGui.SameLine(0f, 0f);
            Inline(" stay on one line.");
            if (Link("Open on Universalis"))
                _page = 0;

            Section("Badges and pills");
            Badge("Repriced", Tone.Good);
            Next();
            Badge("Held at floor", Tone.Warn);
            Next();
            Badge("Failed", Tone.Bad);
            Next();
            Badge("Skipped", Tone.Info);
            Next();
            Badge("Idle", Tone.Muted);
            Pill("v1.4.2.0", Tone.Gold);
            Next();
            Pill("14 items");
            Next();
            Pill("New", Tone.Gold, solid: true);
        }

        private static readonly Column[] _columns =
        [
            Column.Fixed(26f),
            Column.Stretch("Item", 2.6f),
            Column.Fit("World") with { HideBelow = 640f },
            Column.Number("Qty"),
            Column.Number("Unit price") with { HideBelow = 520f },
            Column.Number("Total"),
            Column.Fit("Status"),
        ];

        private static void Tables()
        {
            Section("Data table");
            using (Card("tablecard", padding: Space.Sm))
            {
                using var t = Table("plan", _columns, RowSize.Tall);
                if (t.Open)
                {
                    string? world = null;
                    bool groupOpen = true;
                    long total = 0;
                    for (int i = 0; i < _items.Length; i++)
                    {
                        var item = _items[i];
                        total += item.Qty * item.Unit;
                        if (item.World != world)
                        {
                            world = item.World;
                            groupOpen = t.Group(world, "3 items");
                        }
                        if (!groupOpen)
                            continue;
                        bool selected = _selected.Contains(i);
                        if (t.Row(selected) && !_selected.Remove(i))
                            _selected.Add(i);
                        if (t.Cell() && Checkbox($"##pick{i}", ref selected))
                        {
                            if (!_selected.Remove(i))
                                _selected.Add(i);
                        }
                        t.Text(item.Name, item.Note);
                        t.Text(item.World, Tone.Muted);
                        t.Number(item.Qty.ToString("N0"));
                        t.Number(item.Unit.ToString("N0"));
                        t.Number((item.Qty * item.Unit).ToString("N0"));
                        t.Badge(item.Status, item.Tone);
                        if (i == 0)
                            t.Detail(() =>
                            {
                                Caption("Cheapest listings");
                                ImGui.TextUnformatted("12 at 1,180 from Mirelle's Wares, 40 at 1,195 from Tavvi");
                            });
                    }
                    t.Footer();
                    t.At(1);
                    t.Text($"{_items.Length} items", Tone.Muted);
                    t.At(5);
                    t.Number(total.ToString("N0"));
                }
            }

            Section("Compact rows");
            using (Card("compactcard", padding: Space.Sm))
            {
                using var t = Table("log", [Column.Stretch("Retainer"), Column.Number("Listings"), Column.Number("Value"), Column.Fit("Last visit") with { HideBelow = 380f }], RowSize.Compact);
                if (t.Open)
                {
                    (string, int, int, string, Tone)[] rows =
                    [
                        ("Mirelle", 20, 1284000, "today", Tone.Muted), ("Tavvi", 18, 612400, "today", Tone.Muted),
                        ("Quill", 7, 88300, "6 days ago", Tone.Warn), ("Basil", 0, 0, "never", Tone.Muted),
                    ];
                    foreach (var (name, n, v, last, tone) in rows)
                    {
                        t.Row();
                        t.Text(name);
                        t.Number(n.ToString());
                        t.Number(v.ToString("N0"));
                        t.Text(last, tone);
                    }
                }
            }
        }

        private static readonly (Justify Justify, string Name)[] _justifies =
            [(Justify.Start, "Start"), (Justify.Center, "Center"), (Justify.End, "End"), (Justify.Between, "Between")];

        private static void LayoutPage()
        {
            Section("Containers");
            using (var cols = Columns("demo", Track.Fr(2f, 280f), Track.Fr(1f, 200f)))
            {
                cols.Next();
                using (Card("wide"))
                {
                    Caption("Columns: 2fr");
                    Text("Regions sit side by side and share the width by weight. Under their minimum widths they stack.");
                }
                cols.Next();
                using (Card("narrow"))
                {
                    Caption("1fr");
                    Text("Text wraps inside its own region.");
                }
            }
            ImGui.Dummy(new Vector2(0f, Space.Sm));
            foreach (var (justify, name) in _justifies)
            {
                using (Card("justify" + name, raised: false, padding: Space.Sm, fill: Palette.Raised))
                {
                    using var row = Row("row" + name, justify);
                    using (row.Item()) Caption($"Row, {name}");
                    using (row.Item()) Pill("one");
                    using (row.Item()) Pill("two");
                    using (row.Item()) Badge("three", Tone.Good);
                }
            }
            using (Scroll("scrolldemo", Px(96f)))
            {
                for (int i = 1; i <= 12; i++)
                    Text($"Scroll region line {i}: a fixed-height area with its own scrollbar.", i % 4 == 0 ? Tone.Muted : Tone.Default);
            }


            if (Section("Cards", "Reset to defaults"))
                _filter = 0;
            using (Card("card"))
            {
                Text("A card sizes itself to what it holds, with a soft lift and a hairline.");
                Hint("Nested cards turn the lift off and use the raised fill.");
            }

            Section("Figures");
            using (var g = Grid("stats", 4))
            {
                if (g.Open)
                {
                    g.Next();
                    Stat("value", "Listed value", "4.4M", "+212k this week", Tone.Good);
                    g.Next();
                    Stat("listings", "Listings", "79", "of 120 slots");
                    g.Next();
                    Stat("undercut", "Undercut today", "14", "3 held at floor", Tone.Warn);
                    g.Next();
                    Stat("last", "Last run", "3 min", "next in 57 min");
                }
            }

            Section("Folds");
            using (var fold = Collapsible("rules", "Undercut rules", "4 rules", startOpen: true))
            {
                if (fold.Open)
                    Text("Content sits on the card surface under a header one step lighter.", Tone.Muted);
            }
            using (var fold = Collapsible("advanced", "Advanced"))
            {
                if (fold.Open)
                    Text("Folded away until asked for.", Tone.Muted);
            }
            using (var fold = Collapsible("step", "Step 2: cross the pair", "Now", metaTone: Tone.Gold))
            {
                if (fold.Open)
                    Text("A meta in a tone marks the fold's state.", Tone.Muted);
            }
            Text("Hover for a tooltip in several tones.", Tone.Muted);
            if (TipDue())
                using (TipBody())
                {
                    Inline("Bed 3: growing, stage 2");
                    Inline("Wilts in 4 hours.", Tone.Warn);
                    Inline("Seen 2 hours ago.", Tone.Muted);
                }
            Divider();
        }

        private static void FeedbackPage()
        {
            Section("Notices");
            Notice(Tone.Warn, "Dry run is off: prices will change on the board.");
            Notice(Tone.Bad, "The board timed out on Hingan Flooring.");
            Notice(Tone.Info, "AutoRetainer is paused while this runs.");
            Notice(Tone.Good, "14 listings repriced.");

            Section("Progress");
            Progress(0.43f, "Repricing Tavvi", "6 of 14");
            Progress(0.93f, "Saddlebag", "65 of 70", Tone.Warn);
            ImGui.Dummy(new Vector2(0f, Space.Sm));
            Spinner("Waiting for the market board.");
        }

        private static readonly NavItem[] _nav =
        [
            new(FontAwesomeIcon.Home, "Overview"),
            new(FontAwesomeIcon.Users, "Retainers"),
            new(FontAwesomeIcon.Tag, "Pricing"),
            new(FontAwesomeIcon.History, "History", Badge: 2),
            new(FontAwesomeIcon.Bug, "Debug", Enabled: false),
        ];

        private static void ShellPage()
        {
            Hint("The shell inside a card; narrow the window below 560 px to see the icon rail.");
            using (Card("shellcard", padding: 0f))
            {
                if (ImGui.BeginChild("##shellhost", new Vector2(0f, Px(320f))))
                {
                    using (Shell("gallery", new Brand("AutoPincher", "v0.1.1.0"), _nav, ref _navPage, () => Quiet("Settings")))
                    {
                        PageHeader(_nav[_navPage].Label, "The page for the selected row draws here, in its own scrolling region.");
                    }
                }
                ImGui.EndChild();
            }
        }
    }
}
