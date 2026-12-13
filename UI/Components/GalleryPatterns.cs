using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace XivHubPluginKit.UI;

public static partial class Hub
{
    /// <summary>
    /// The gallery's Patterns tab: whole screens the XivHub plugins keep building, laid out with the
    /// library. Each page names the plugins it comes from and what it changes about them.
    /// </summary>
    private static partial class GalleryState
    {
        private static int _pattern;
        private static readonly string[] _patterns = ["Run", "Settings", "Browse", "Library", "Messages"];

        private static void Patterns()
        {
            Tabs("patterns", _patterns, ref _pattern);
            switch (_pattern)
            {
                case 0: RunPattern(); break;
                case 1: SettingsPattern(); break;
                case 2: BrowsePattern(); break;
                case 3: LibraryPattern(); break;
                default: MessagesPattern(); break;
            }
        }

        private static void Origin(string from, string change)
        {
            Text($"From {from}.", Tone.Muted);
            Text(change, Tone.Muted);
            ImGui.Dummy(new Vector2(0f, Space.Xs));
        }

        // --- Run: a job with a state, controls, progress and a log ----------------------

        private static bool _running = true;
        private static bool _paused;

        private static readonly (string Time, string Line, Tone Tone)[] _log =
        [
            ("12:41", "Repriced Rarefied Mythril Ingot to 1,179.", Tone.Good),
            ("12:41", "Held Rarefied Cobalt Ingot at its floor of 640.", Tone.Warn),
            ("12:40", "Repriced Grade 8 Tincture of Strength to 4,178.", Tone.Good),
            ("12:40", "The board timed out on Hingan Flooring; skipped.", Tone.Bad),
            ("12:39", "Opened Tavvi's sell list: 14 listings.", Tone.Default),
            ("12:39", "Walked to the summoning bell.", Tone.Muted),
        ];

        private static void RunPattern()
        {
            Origin("SealHunter, InventoryCleaner, RetainerReach, Furnisher staging, ModCapture and CrystalTable",
                "One card owns the run: state and controls on one line, progress under them, the details aligned in facts, the log in its own scroll region. Replaces status text lines at SameLine(110) and a separate Start/Stop bar.");

            using (Card("run"))
            {
                using (var bar = Row("runbar", Justify.Between))
                {
                    using (bar.Item())
                    {
                        using var title = Row("runtitle");
                        using (title.Item())
                        {
                            using (Fonts.Title("Repricing retainers"))
                                ImGui.TextUnformatted("Repricing retainers");
                        }
                        using (title.Item())
                            Badge(!_running ? "Stopped" : _paused ? "Paused" : "Running", !_running ? Tone.Muted : _paused ? Tone.Warn : Tone.Good);
                    }
                    using (bar.Item())
                    {
                        using var actions = Row("runactions");
                        if (_running)
                        {
                            using (actions.Item())
                            {
                                if (Secondary(_paused ? "Resume" : "Pause"))
                                    _paused = !_paused;
                            }
                            using (actions.Item())
                            {
                                if (Danger("Stop"))
                                    _running = false;
                            }
                        }
                        else
                        {
                            using (actions.Item())
                            {
                                if (Primary("Start"))
                                    (_running, _paused) = (true, false);
                            }
                        }
                    }
                }

                ImGui.Dummy(new Vector2(0f, Space.Xs));
                Progress(0.43f, "Tavvi, listing 6 of 14", "3 of 7 retainers");
                ImGui.Dummy(new Vector2(0f, Space.Sm));

                using (var cols = Columns("runcols", Track.Fr(1f, 220f), Track.Fr(1.4f, 280f)))
                {
                    cols.Next();
                    using (var f = Facts("runfacts"))
                    {
                        f.Row("World", "Lich");
                        f.Row("Retainer", "Tavvi");
                        f.Row("Repriced", "11", Tone.Good);
                        f.Row("Held at floor", "2", Tone.Warn);
                        f.Row("Failed", "1", Tone.Bad);
                        if (f.Custom("Time left"))
                            Spinner("about 4 min");
                    }
                    cols.Next();
                    Caption("Activity");
                    using (Scroll("runlog", Px(150f)))
                    {
                        foreach (var (time, line, tone) in _log)
                        {
                            Inline(time, Tone.Muted);
                            ImGui.SameLine(0f, Space.Sm);
                            Text(line, tone);
                        }
                    }
                }
            }
        }

        // --- Settings: groups of setting rows --------------------------------------------

        private static bool _undercut = true, _hqOnly, _notify = true, _dryRun, _skipBusy = true;
        private static float _floor = 110f, _delay = 600f;
        private static int _below;

        private static void SettingsPattern()
        {
            Origin("GposeDirector, BlackjackDealer and the FFMarketConnector settings",
                "Settings grouped by what they affect, each with a line saying what it does and its control at the right. Replaces long stacks of checkboxes with the explanation hidden in a tooltip.");

            using var cols = Columns("settingscols", Track.Settings(), Track.Settings());
            cols.Next();
            using (var s = SettingsGroup("repricing", "Repricing"))
            {
                s.Switch("Undercut by 1 gil", "List 1 gil under the cheapest other seller.", ref _undercut);
                s.Slider("Floor", "Never below this share of what an NPC pays.", ref _floor, 50f, 200f, "0", "%",
                         help: "Other sellers can drag sale prices down; they can't drag down what an NPC pays.");
                s.Choice("Below the floor", "When the board is under your floor.", _comboItems, ref _below);
                s.Switch("HQ listings only", null, ref _hqOnly);
            }
            cols.Next();
            using (var s = SettingsGroup("safety", "Safety"))
            {
                s.Switch("Dry run", "Show the prices it would set; change nothing.", ref _dryRun);
                s.Switch("Skip busy retainers", "Leave retainers on a venture alone.", ref _skipBusy);
                s.Slider("Delay between listings", "Longer is gentler on the server.", ref _delay, 200f, 2000f, "0", " ms");
                s.Switch("Notify when done", null, ref _notify);
            }
        }

        // --- Browse: toolbar, filters, a view switch over one data set --------------------

        private static int _browseView;
        private static int _category;
        private static string _browseQuery = string.Empty;
        private static readonly string[] _views = ["Table", "Grouped", "Grid"];
        private static readonly MenuItem[] _rowMenu =
        [
            new("Open on Universalis", Icon: FontAwesomeIcon.ExternalLinkAlt),
            new("Copy item name", Icon: FontAwesomeIcon.Copy),
            new("Withdraw all", Icon: FontAwesomeIcon.Download),
            new("Discard", Tone.Bad, Icon: FontAwesomeIcon.Trash),
        ];

        private static readonly Column[] _browseColumns =
        [
            Column.Stretch("Item", 2.4f),
            Column.Fit("Retainer") with { HideBelow = 560f },
            Column.Number("Qty"),
            Column.Number("Value") with { HideBelow = 460f, StartSort = SortStart.Descending },
            Column.Fixed(40f),
        ];

        private static void BrowsePattern()
        {
            Origin("RetainerReach, Furnisher and PartyPlanner",
                "One toolbar: filters at the left, the view switch and search at the right, wrapping when narrow. Row actions live in a menu that shows on hover. Replaces a radio group in an options popup and nine fixed-width columns.");

            using (var bar = Row("browsebar", Justify.Between))
            {
                using (bar.Item())
                {
                    using var chips = Row("browsechips", gap: Space.Xs);
                    string[] cats = ["All", "Materials", "Gear", "Furnishings"];
                    int[] counts = [124, 61, 38, 25];
                    for (int i = 0; i < cats.Length; i++)
                    {
                        using (chips.Item())
                        {
                            if (Chip(cats[i], _category == i, counts[i]))
                                _category = i;
                        }
                    }
                }
                using (bar.Item())
                {
                    using var right = Row("browseright");
                    using (right.Item()) Segmented("browseview", _views, ref _browseView);
                    using (right.Item()) Search("##browsesearch", "Find an item", ref _browseQuery, Px(200f));
                }
            }
            ImGui.Dummy(new Vector2(0f, Space.Xs));

            switch (_browseView)
            {
                case 0: BrowseTable(grouped: false); break;
                case 1: BrowseTable(grouped: true); break;
                default: BrowseGrid(); break;
            }
        }

        private static void BrowseTable(bool grouped)
        {
            using (Card("browsecard", padding: Space.Sm))
            {
                using var t = Table("browse", _browseColumns);
                if (!t.Open)
                    return;
                string? owner = null;
                bool open = true;
                for (int i = 0; i < _items.Length; i++)
                {
                    var item = _items[i];
                    string retainer = i % 2 == 0 ? "Mirelle" : "Tavvi";
                    if (grouped && retainer != owner)
                    {
                        owner = retainer;
                        open = t.Group(retainer, "3 stacks");
                    }
                    if (grouped && !open)
                        continue;
                    t.Row();
                    t.Text(item.Name);
                    t.Text(retainer, Tone.Muted);
                    t.Number(item.Qty.ToString("N0"));
                    t.Number((item.Qty * item.Unit).ToString("N0"));
                    if ((t.RowHovered || MenuOpen($"row{i}")) && t.Cell())
                        Menu($"row{i}", FontAwesomeIcon.EllipsisH, "More actions", _rowMenu);
                    else
                        t.Skip();
                }
            }
        }

        private static void BrowseGrid()
        {
            using var g = Grid("browsegrid", 6, 140f);
            if (!g.Open)
                return;
            for (int i = 0; i < _items.Length * 2; i++)
            {
                var item = _items[i % _items.Length];
                g.Next();
                using (Card($"tile{i}", raised: false, padding: Space.Sm, fill: Palette.Raised))
                {
                    var pos = ImGui.GetCursorScreenPos();
                    float side = Px(36f);
                    var draw = ImGui.GetWindowDrawList();
                    draw.AddRectFilled(pos, pos + new Vector2(side), U32(Palette.Active), Radius.Sm);
                    string qty = item.Qty.ToString();
                    var q = ImGui.CalcTextSize(qty);
                    draw.AddText(pos + new Vector2(side - q.X - Px(2f), side - q.Y), U32(Palette.Text), qty);
                    ImGui.Dummy(new Vector2(side));
                    Text(item.Name);
                    Inline(item.World, Tone.Muted);
                }
            }
        }

        // --- Library: master list and detail ------------------------------------------------

        private static int _libraryPick = 0;
        private static string _libraryQuery = string.Empty;

        private static readonly (string Name, string Note, string Tag, Tone TagTone)[] _designs =
        [
            ("Moonfire Faire", "Zhyra, Lich", "Event", Tone.Gold),
            ("Ishgard formal", "Zhyra, Lich", "Saved", Tone.Muted),
            ("Raid night", "Mirelle, Odin", "Applied", Tone.Good),
            ("Gathering set", "Zhyra, Lich", "Saved", Tone.Muted),
            ("Old import", "unknown source", "Broken", Tone.Bad),
        ];

        private static void LibraryPattern()
        {
            Origin("GlamourLink's library, EmoteStudio and PluginProfiler",
                "A list at the left and the picked item's detail at the right; under 560 px they stack. Replaces a 260 px child of selectables and a modal for delete.");

            using var cols = Columns("library", Track.Fixed(260f), Track.Fr(1f, 280f));
            cols.Next();
            Search("##librarysearch", "Search designs", ref _libraryQuery, ImGui.GetContentRegionAvail().X);
            ImGui.Dummy(new Vector2(0f, Space.Xs));
            using (Scroll("librarylist", Px(300f)))
            {
                for (int i = 0; i < _designs.Length; i++)
                {
                    var d = _designs[i];
                    if (ListItem($"design{i}", d.Name, d.Note, _libraryPick == i, FontAwesomeIcon.Tshirt, d.Tag, d.TagTone))
                        _libraryPick = i;
                }
            }

            cols.Next();
            if (_libraryPick < 0)
            {
                if (Empty(FontAwesomeIcon.Tshirt, "No design picked", "Pick a design at the left to see its pieces and apply it.", "Import from a link"))
                    _libraryPick = 0;
                return;
            }

            var pick = _designs[_libraryPick];
            using (Card("librarydetail"))
            {
                using (var bar = Row("detailbar", Justify.Between))
                {
                    using (bar.Item())
                    {
                        using (Fonts.Display(pick.Name))
                            ImGui.TextUnformatted(pick.Name);
                    }
                    using (bar.Item()) Badge(pick.Tag, pick.TagTone);
                }
                using (var f = Facts("designfacts"))
                {
                    f.Row("Owner", pick.Note);
                    f.Row("Pieces", "11 of 12 owned");
                    f.Row("Dyes", "Jet Black, Pure White");
                    if (f.Custom("Source"))
                        Link("xivhub.net/glamour/4821");
                }
                Divider();
                using (var actions = Row("detailactions"))
                {
                    using (actions.Item()) Primary("Apply to me");
                    using (actions.Item()) Secondary("Refetch");
                    using (actions.Item())
                    {
                        if (Confirm("Delete", "Delete this design?"))
                            _libraryPick = -1;
                    }
                }
            }
        }

        // --- Messages: banners with actions, confirm in place, empty state, event cards --------

        private static bool _offerTaken;

        private static void MessagesPattern()
        {
            Origin("Furnisher's banners, BlackjackAdvisor's rule offers, BlackjackDealer's undo, EmoteStudio's empty states and PartyPlanner's event cards",
                "Each message carries its own action. Confirming happens in place, without a modal.");

            if (!_offerTaken && Notice(Tone.Info, "The dealer stands on soft 17 at this table. Use that rule for the odds?", "Use it"))
                _offerTaken = true;
            Notice(Tone.Warn, "3 items are cheaper on Odin than on your world.", "Show route");
            Notice(Tone.Bad, "Universalis did not answer for 3 items; prices shown are 2 hours old.", "Retry");

            ImGui.Dummy(new Vector2(0f, Space.Sm));
            using (var cols = Columns("messagecols", Track.Fr(1f, 300f), Track.Fr(1f, 300f)))
            {
                cols.Next();
                using (Card("undo"))
                {
                    Section("Undo the last round");
                    Text("Gives back every bet and payout from round 14.", Tone.Muted);
                    ImGui.Dummy(new Vector2(0f, Space.Xs));
                    Confirm("Undo round 14", "Undo round 14?", ButtonKind.Secondary);
                }
                cols.Next();
                using (Card("emptycard"))
                    Empty(FontAwesomeIcon.Film, "No scenes yet", "A scene holds actors, their clips and the camera. Start one to begin.", "New scene");
            }

            ImGui.Dummy(new Vector2(0f, Space.Sm));
            Section("Event cards");
            using var g = Grid("events", 3, 260f);
            if (!g.Open)
                return;
            (string Title, string Where, string When, string Status, Tone Tone)[] events =
            [
                ("Moonlit Masquerade", "Lich, Lavender Beds W12 P30", "Now, until 23:00", "Happening now", Tone.Good),
                ("Fishing derby", "Odin, Limsa Lominsa", "Starts in 25 min", "Starts soon", Tone.Warn),
                ("Housing tour", "Cerberus, Shirogane W4", "Saturday 20:00", "Upcoming", Tone.Muted),
            ];
            foreach (var e in events)
            {
                g.Next();
                using (Card("event" + e.Title))
                {
                    Badge(e.Status, e.Tone);
                    using (Fonts.Title(e.Title))
                        ImGui.TextUnformatted(e.Title);
                    Text(e.Where, Tone.Muted);
                    Text(e.When);
                    using var fold = Collapsible("eventmore" + e.Title, "More details");
                    if (fold.Open)
                        Text("Bring a mask. Music by the Lich Bards Guild from 21:00.", Tone.Muted);
                }
            }
        }
    }
}
