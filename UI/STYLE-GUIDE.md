# XivHub UI style guide

`UI/` is the component library every XivHub plugin draws its windows with: warm near-black
surfaces, one warm gold accent, the game's Jupiter serif for titles, pill buttons, and tables built
for market and inventory data. It depends on Dalamud and nothing else. Everything is one static
class, `Hub`, in namespace `XivHubPluginKit.UI`.

To see every component in its states, build `tools/UiGallery`, load it as a dev plugin and type
`/hubui` in game. Its Patterns tab shows whole screens built from the components; its code is the
worked example for everything below. Moving a plugin from the old `HubStyle`/`HubText`/`HubTable`
helpers is a separate document: `UI/MIGRATION.md`.

## Wiring a plugin

1. Link the whole library with one line in the plugin's csproj. A new file in `UI/` then reaches
   every plugin on its next build without a csproj edit.

   ```xml
   <Compile Include="..\..\XivHubPluginKit\UI\**\*.cs" LinkBase="Kit\UI" />
   ```

2. Initialise it in the plugin constructor and dispose it in `Dispose`. This loads the shared
   settings and the title fonts.

   ```csharp
   Hub.Init(PluginInterface.UiBuilder, PluginInterface.GetPluginConfigDirectory(),
            (msg, ex) => Log.Warning(ex, msg));
   // in Dispose()
   Hub.Dispose();
   ```

3. Wrap the plugin's whole draw in the theme, once. Every window then has themed inputs, combos and
   scrollbars without knowing the theme exists.

   ```csharp
   private void Draw()
   {
       Hub.Theme.Push();
       try { WindowSystem.Draw(); }
       finally { Hub.Theme.Pop(); }
   }
   ```

4. Lay the main window out with `Hub.Shell`, call `Hub.Theme.FocusGlow()` at the top of its
   `Draw`, and put `Hub.ThemeEditor()` on the settings page.

5. Run `tools/ui-lint.sh <plugin dir>` before each commit that touches UI code. It exits 1 on any raw
   ImGui call the library replaces.

The settings (theme on or off, window opacity, density, colour overrides) live once for every
plugin, in `pluginConfigs/XivHub/ui.json`.

## The rules

**Gold marks what the user can act on and what is selected, and its strength ranks them.**

| Strength | Where |
|---|---|
| Solid gold, dark text | `Hub.Primary`: the one action a window exists for. One per window. |
| Gold outline on hover | every other button (`Hub.Secondary`) |
| Gold underline or bar | the selected tab, the selected sidebar row, the selected list row |
| Gold mark | a checked box, a switch that is on, a slider, the sorted column's header |

A selected chip or segment is a light fill with bright text, never solid gold. Totals, figures and
headings stay in text colours: they are information, not actions. A window with two solid golds has
a hierarchy problem; pick one primary.

**Tones mean one thing each.** Pass a `Hub.Tone` rather than a colour.

| Tone | Means | Not |
|---|---|---|
| `Good` | A realised gain: repriced, bought, cheapest | "this button is safe" |
| `Warn` | Reversible caution: held back, dry run off, price rising | something already broken |
| `Bad` | A failure that already happened | a risky but valid action (that is `Hub.Danger`) |
| `Info` | Inert reference: ids, links, skipped, already owned | a call to action |
| `Muted` | Secondary text: captions, units, what a setting does | disabled text |
| `Gold` | A version pill, a "new" marker | a status |

**Content sits on opaque surfaces.** The window background can be see-through (the window opacity
setting, 94% by default), so put text, tables and controls on a `Card` or the shell's page rather
than straight on the window when a page is dense. Table fades blend into the card colour, which
only matches when the card is opaque.

**Surfaces are separated by hairlines.** The surfaces sit close in lightness (`Window` `#0b0b0d`,
`Surface` `#141416`, `Raised` `#1b1b1f`), so `Palette.Line` draws the edges. Inside a card, nested
surfaces use `Raised` with no shadow.

**Text.**

- Coloured text wraps: use `Hub.Text`. `Hub.Inline` does not wrap; use it for a fragment joined to
  the previous one with `ImGui.SameLine(0f, 0f)`, the one place `SameLine` stays.
- No "…" (U+2026) anywhere: the game font draws it as three spaced dots. Long cell text fades out
  instead, which `Hub.Table` does for you. No "−" (U+2212) either; it renders as "=".
- The Jupiter title face covers ASCII and typographic quotes and dashes. A title with any other
  character falls back to the body font by itself.
- End a status line with a full stop. Name a button that opens a window after the window.

**Domain colour is not theme colour.** A category legend that has to stay distinguishable at a
glance (a card table's felt, five inventory categories) is the plugin's own and stays local. Keep
its hues outside 30° to 50°, where gold sits, and match their chroma to each other.

A single "this failed" red is not domain colour: it is `Tone.Bad`.

**What the library cannot reach.** Widgets drawn inside another plugin's window (a button in
AutoRetainer's overlay), Dalamud's toasts and server info bar, and anything the game renders (item
icons, rarity colours) stay as their owner draws them.

## Resizing

Every window must work from its minimum size up, and nothing should jump as it is dragged.

- Put components side by side with `Hub.Next()` between them, or inside a `Hub.Row`, never with
  `ImGui.SameLine()`: the next component stays on the line only if it fits, and wraps otherwise.
- Put regions side by side with `Hub.Columns`. They stack when the window is narrower than their
  minimum widths added up.
- `Hub.Tabs` wraps onto a second row of tabs; `Hub.Grid` drops columns; `Hub.Table` drops the
  columns marked `HideBelow`; `Hub.Shell` eases down to an icon rail under 560 px.
- Never size anything from a literal window width. Read `ImGui.GetContentRegionAvail().X`, or pass
  sizes through `Hub.Px` and the tokens.
- A table that fills the rest of the window takes `height: Hub.FillHeight()`, inside its card or
  not; `below:` keeps room for a footer after it.
- Give a window a `SizeConstraints` minimum and check it there in game.

## Tokens

| Token | Values | Use |
|---|---|---|
| `Hub.Palette.*` | `Ground`, `Window`, `Sunken`, `Surface`, `Raised`, `Hover`, `Active`; `Line`, `LineStrong`; `Text`, `Muted`, `Placeholder`, `Faint`; `Gold`, `GoldBright`, `GoldPressed`, `GoldInk`; `Good`, `Warn`, `Bad`, `Info`, `Focus` | every colour; `Palette.Of(tone)` for a tone |
| `Hub.Space.*` | `Xs` 4, `Sm` 8, `Md` 12, `Lg` 16, `Xl` 24 | every gap and padding, scaled by UI scale and density |
| `Hub.Radius.*` | `Sm` 4, `Md` 8, `Lg` 12 | fields `Md`, cards `Lg`; pills use half their height |
| `Hub.RowHeight(px, lines)` | | a hand-drawn row, shrunk by density but never below its text |
| `Hub.Px(v)` | | any other literal size, scaled by the game's UI scale |
| `Hub.Fonts.Title(text)`, `Display(text)`, `Figure()` | | `using (Hub.Fonts.Title(t)) ImGui.TextUnformatted(t);` Jupiter 20 and 23 for titles, Axis 18 for large figures; null (body font) until loaded |

Density is one setting with three values: `Comfortable` (gaps at 100%, rows at 100%), `Compact`
(70%, 85%) and `Dense` (50%, 72%).

## Components

All sizes follow the UI scale and density. A label argument follows ImGui's `text##id` convention.
Interactive components show a blue ring when they have keyboard or gamepad focus.

### Actions

| Call | Use for |
|---|---|
| `Hub.Primary(label)` | the one action the window exists for |
| `Hub.Secondary(label)` | every other action |
| `Hub.Quiet(label)` | low-stakes actions beside others: cancel, clear filters |
| `Hub.Danger(label)` | deleting or overwriting something the user made |
| `Hub.Confirm(label, question)` | an action that cannot be undone: the first click asks again in place, only "Yes" returns true; disarms after 5 s; `yes` and `keep` rename the two buttons for a plugin in another language |
| `Hub.SmallButton(label, kind)` | a 22 px button in a table row or toolbar |
| `Hub.IconButton(id, icon, tooltip)` | a round icon button; the tooltip is required |
| `Hub.Menu(id, icon, tooltip, items)` | the extra actions of a row or card; returns the index picked or -1 |
| `Hub.Link(label)` | opening a page or a URL, never changing game state |

Each button returns true on the frame it is clicked. `enabled: false` keeps it in place and drops its
gold. A `Hub.Menu` shown only while its row is hovered must keep drawing while
`Hub.MenuOpen(id)` is true, or its list closes as the pointer moves into it.

### Choices and input

| Call | Use for |
|---|---|
| `Hub.Switch(label, ref on)` | a setting that takes effect at once |
| `Hub.Checkbox(label, ref on)` | a choice inside a form or a table row |
| `Hub.Radio(label, selected)` | one of a few exclusive options; true when picked, the caller selects it |
| `Hub.Segmented(id, options, ref index)` | switching between two to four views |
| `Hub.Chip(label, selected, count)` | a filter over a list |
| `Hub.Select(id, options, ref index)` | one choice out of more than four |
| `Hub.Slider(id, ref value, min, max, format, suffix)` | a value in a range |
| `Hub.Search(id, hint, ref text, width)` | filtering a list by text |
| `Hub.Field(label, help)` then an ImGui input | a labelled form field; the input fills up to 420 px |
| `Hub.Hint(text)` | the line under a field that says what it does |

Plain `ImGui.InputText`, `InputTextWithHint`, `InputInt` and `InputFloat` are fine after
`Hub.Field`: the theme dresses them. Use `Hub.Select` and `Hub.Slider` instead of `ImGui.Combo` and
`ImGui.SliderFloat`, which do not match the rest.

### Text and status

| Call | Use for |
|---|---|
| `Hub.Text(text, tone)` | any sentence, wrapped |
| `Hub.Inline(text, tone)` | a fragment joined with `ImGui.SameLine(0f, 0f)` |
| `Hub.Caption(text)` | a muted label over a value |
| `Hub.Badge(text, tone)` | the status of a row or a run |
| `Hub.Pill(text, tone, solid)` | a version, a count, a "new" marker |
| `Hub.Tip(text)` | a tooltip on the previous item, after the pointer rests `Hub.TipDelay` (1 s); build a costly text only inside `if (Hub.TipDue())` |
| `Hub.TipBody()` | a tooltip of several lines in different tones, drawn by the caller with `Hub.Inline`: `if (Hub.TipDue()) using (Hub.TipBody()) { … }` (`t.TipDue()` in a table) |
| `Hub.HelpMarker(text)` | a "?" after a label that explains it |
| `Hub.Facts(id)`, `f.Row(label, value, tone)`, `f.Custom(label)` | label and value pairs whose values line up; `Custom` lets the value be a badge, link or spinner |

### Pages and sections

| Call | Use for |
|---|---|
| `Hub.Shell(id, brand, pages, ref page)` | a main window: sidebar of pages, content beside it; `Brand.Mark` draws a plugin's own logo in place of the XivHub mark |
| `Hub.Tabs(id, labels, ref index, counts)` | switching pages inside a page |
| `Hub.PageHeader(title, intro)` | the top of a page |
| `Hub.Section(title, action)` | a heading inside a page or card, with an optional action at the right |
| `Hub.Card(id)` | grouping related content; sizes to what it holds |
| `Hub.Collapsible(id, title, meta)` | content most users leave alone ("Advanced"); `metaTone` colours the meta as a state ("Now", "3 due"), `forceOpen: true` on one frame opens a fold the page jumps to |
| `Hub.SettingsGroup(id, title)`, then `s.Switch`, `s.Slider`, `s.Number`, `s.Input`, `s.Choice`, `s.Action` | a titled card of settings, one row each: name, a one-sentence description, the rest in `help` behind a "?", the control at the right. Each returns true when the value changes (`s.Input` when the field is left): `if (s.Switch("Dry run", "Buy nothing.", ref cfg.DryRun)) cfg.Save();`. `s.Row` is for a control the library lacks. Put groups side by side in `Track.Settings()` columns |
| `Hub.ListItem(id, title, subtitle, selected, icon, badge, tone)` | a row of a master list |
| `Hub.Stat(id, caption, value, note, tone)` | one figure, in a `Hub.Grid` |
| `Hub.Empty(icon, title, text, action)` | a page or pane with nothing in it yet |
| `Hub.Divider()` | a break between unrelated blocks inside a card |

### Containers

Containers arrange other components, like `div`s with flex or grid. They nest: columns of cards, a
row inside a card, a two-column form inside a card.

| Call | Like | Use for |
|---|---|---|
| `Hub.Columns(id, Track.Fr(2), Track.Fr(1))` | `grid-template-columns: 2fr 1fr` | regions side by side; `cols.Next()` before each. Tracks: `Fr(weight, min)`, `Fixed(px)`, `Fit(min)`, `Settings(controlWidth)`. |
| `Hub.Row(id, Justify.Between)` | `display: flex; justify-content` | items on a line, `using (row.Item()) …` around each; `Start`, `Center`, `End`, `Between`; vertically centred; wraps when it does not fit |
| `Hub.Next()` | inline flow | the next component on this line if it fits, else the next line |
| `Hub.Stack(gap)` | `flex-direction: column; gap` | a vertical list with a set gap (`Hub.Space.*`) |
| `Hub.Grid(id, maxColumns, minCellWidth)` | `repeat(auto-fit, minmax(…))` | equal tiles that wrap onto more rows; `g.Next()` before each |
| `Hub.Scroll(id, height)` | `overflow: auto` | a fixed-height region with its own scrollbar |
| `Hub.Card(id)` | a padded, bordered box | grouping related content |

- A toolbar is a `Row` with `Justify.Between`: filters in the first item, actions in the last.
- A form is a `Card` holding `Columns` of `Field`s; a settings page is `Columns` of `SettingsGroup`s.
- A dashboard is a `Grid` of `Stat`s over `Columns` of `Card`s.
- `Row` places items from the sizes they had last frame, so a row shown for the first time settles on
  its second frame. Give every `Row`, `Columns`, `Grid`, `Card` and `Table` an id unique in its
  window.

### Tables

`Hub.Table` is for data; `Hub.Grid` is for layout. A table takes its columns up front and rows of
cells after:

```csharp
Hub.Column[] columns =
[
    Hub.Column.Fixed(26f),                                    // a checkbox
    Hub.Column.Stretch("Item", 2.6f),                         // every table has one stretch column
    Hub.Column.Fit("World") with { HideBelow = 640f },        // dropped while the table is under 640 px
    Hub.Column.Number("Total"),
    Hub.Column.Fit("Status"),
];

using (Hub.Card("plan", padding: Hub.Space.Sm))
{
    using var t = Hub.Table("plan", columns, Hub.RowSize.Tall);
    if (!t.Open)
        return;
    if (t.SortChanged)
        Sort(rows, t.SortColumn, t.SortAscending);

    foreach (var row in rows)
    {
        if (t.Row(row.Selected))
            row.Selected = !row.Selected;
        if (t.Cell())
            Hub.Checkbox($"##pick{row.Id}", ref row.Selected);
        t.Text(row.Name, row.Note);
        t.Text(row.World, Hub.Tone.Muted);
        t.Number(row.Total.ToString("N0", CultureInfo.InvariantCulture));
        t.Badge(row.Status, row.Tone);
    }
    t.Footer();
    t.At(3);
    t.Number(rows.Sum(r => r.Total).ToString("N0", CultureInfo.InvariantCulture));
}
```

- Rows: `RowSize.Tall` (40 px, a name and a second line), `Normal` (32 px), `Compact` (24 px).
- Cells fill left to right in declared order: `t.Text`, `t.Number`, `t.Badge`, or `t.Cell()` before
  any widget. `t.At(column)` jumps; `t.Skip()` leaves one empty. A call for a column hidden by
  `HideBelow` draws nothing.
- `t.Row(selected)` returns true when the row is clicked outside its own widgets.
- `t.Group(label, meta)` starts a group band; clicking it folds the group and the table remembers.
  It returns true while the group is open: skip the group's rows when it returns false.
- `t.Detail(draw)` adds a row under the current one for a few short lines. ImGui tables have no
  column span, so text that wraps still wraps at the first column.
- `t.RowHovered` is true while the row being drawn is hovered: show row actions only then (plus
  `Hub.MenuOpen`).
- `t.SortColumn` is the declared column index, so it does not shift when a column is hidden.
- A tooltip on a cell is `t.Tip(text)` after the cell call, not `Hub.Tip`: a hidden column draws
  nothing, and `Hub.Tip` would land on the cell before it. Every row is drawn every frame, so an
  interpolated tooltip text goes inside `if (t.TipDue())`.
- A table opens sorted by its first sortable column, ascending. To open on another, give that
  column `with { StartSort = Hub.SortStart.Descending }` (or `Ascending`); one column per table.
- Pass `ground:` when the table does not sit on `Palette.Surface`, so long text fades into the
  right colour; `height:` makes it scroll under a frozen header.
- Format gil with `CultureInfo.InvariantCulture`: the game writes "1,180", a Spanish or German
  Windows writes "1.180".
- Columns the player can hide or reorder are not supported yet. A plugin that needs them gets the
  option added to `Hub.Table` first ("Adding a component" below).

### Feedback

| Call | Use for |
|---|---|
| `Hub.Notice(tone, text, action)` | a message about the whole page; true when its optional action is clicked |
| `Hub.Progress(fraction, label, figure, tone)` | work with a known length; with a `tone`, a gauge with a state (a container nearly full is `Warn`) |
| `Hub.Spinner(text)` | work with no known length; say what it waits for |

### Window

| Call | Use for |
|---|---|
| `Hub.Theme.FocusGlow()` | a faint warm edge on the focused window; call at the top of `Draw` |
| `Hub.Theme.Attention(pulse)` | a window that needs the player now; open in `PreDraw`, dispose in `PostDraw` |
| `Hub.ThemeEditor()` | the shared UI settings, on a plugin's settings page |
| `Hub.Gallery()` | every component, for a developer window |

### Patterns

Whole screens the plugins keep building. Each is a page of the gallery's Patterns tab, with its code
in `Components/GalleryPatterns.cs`; copy from there.

| Screen | Built from |
|---|---|
| A run: state, controls, progress, details, log | a `Card` holding a `Row(Justify.Between)` (title and `Badge`, then the run buttons), `Progress`, and `Columns` of `Facts` and a `Scroll` log |
| A settings page | `Columns` of `SettingsGroup`s, one `s.Row(name, what it does)` per setting |
| Browsing a collection | a toolbar `Row` (chips; `Segmented` view switch and `Search`), then a `Table`, a grouped `Table` or a `Grid` of tiles, with a row `Menu` on hover |
| A library | `Columns(Track.Fixed(260), Track.Fr(1))`: `Search` and `ListItem`s in a `Scroll`, then the pick's detail `Card` with `Facts` and actions, or `Empty` when nothing is picked |
| Messages | `Notice` with an action, `Confirm` instead of a modal, `Empty`, event `Card`s in a `Grid` |

## Adding a component

1. Check the tables above first. Most new needs are an existing component with a different label
   or tone.
2. Put it in the `Components/` file for its group, as a `public static` member of `partial class Hub`.
   A new group gets a new file; the wildcard link picks it up.
3. Start an interactive component with `Hub.Interact(id, size, enabled)`. It honours a pending
   `Hub.Next`, and returns a `Hit` with the rect, `Clicked`, `Hovered`, `Focused` and eased `HoverT`
   and `PressT`, so the component itself only draws. Ease a selected state with `SelectedT(bool)`.
   A component that places itself without `Interact` calls `Place(size)` first.
4. Draw with the window draw list, colours from `Palette`, sizes from `Space`, `Radius`,
   `RowHeight` and `Px`. No hex and no `new Vector4` outside `Core/Palette.cs`. A new colour gets a
   name in `Palette` first.
5. Draw `Draw.FocusRing` when `hit.Focused`, and give a disabled state that keeps its place and
   drops its gold.
6. Check it against "ImGui traps" below.
7. Add it to `Gallery.cs` in every state, and to this guide's tables. Build `tools/UiGallery` and
   check it in game with `/hubui` at all three densities and at 100% and 150% UI scale.
8. If plugins should stop calling the ImGui function it replaces, add a line to the rule table in
   `tools/ui-lint.sh`.

## ImGui traps

Each of these shipped once and was caught only in game. A new component, or a change to one, checks
against all of them.

- **Never place an item from its own last-frame size without rounding.** ImGui truncates the cursor
  to a whole pixel after every item, so an item that starts on a fraction measures a pixel taller or
  shorter depending on that fraction. Centring it on that size moves the fraction again, and the
  item wobbles by a pixel every frame, hovered or not. Floor every position computed from a measured
  size (`RowScope.Item` does).
- **A fit table column is sized from the label given to `ImGui.TableHeader`, nothing else.** Content
  drawn into a header row after the call does not count toward the column's width. A header drawn by
  hand still passes its real name to `TableHeader` (invisibly), or a long name over short figures is
  clipped at the column's left edge.
- **Nothing that runs every frame builds a string it may not need.** A table draws every cell of
  every row each frame: a tooltip text, an id or a label built with interpolation there is built
  thousands of times a minute. `Hub.Tip($"...")` and `t.Tip($"...")` take an interpolated-string
  handler (`TipText`) that formats nothing unless the tooltip shows, so write the tooltip plainly;
  only a text that is not one interpolated string (a method call, `a ? b : c`, a `+` with a plain
  `"..."` part) needs `if (Hub.TipDue())`. Make ids unique with `ImRaii.PushId` rather than
  `$"{name}##{i}"`. A new component that formats text it may not draw gets a handler the same way.
- **Two widgets with one id are one widget.** Same label in the same id scope (a toolbar "Refresh"
  and an empty state's "Refresh") and the second never takes a click; this ImGui does not warn. A
  component that draws a button for the caller scopes it (`Hub.Empty` pushes its title), and a
  page gives repeated labels a `##suffix`. The Layout check outlines a shared id and names it.
- **This Dalamud's ImGui has no hover delay** (`ImGuiHoveredFlags` stops at `DockHierarchy`; there
  is no `DelayNormal`, `Stationary` or `ForTooltip`). A tooltip goes through `Hub.Tip`, `t.Tip`,
  `Hub.IconButton` or `TipWaited()`, never a bare `ImGui.SetTooltip`, so it waits `Hub.TipDelay`.
- **A layout that switches at a width needs a column wide enough for it.** `SettingsGroup` stacks
  each control under its text under its control width + 260 px; in a column narrower than that every
  row stacks. Size columns for what goes in them (`Track.Settings(controlWidth)`), not with a round
  number.
- **A clip rect pushed with `intersect: false` replaces the clip it sits in.** Inside a scrolling
  table that drops the table's own clip, so a row scrolled out of view still draws, over the window
  and the game behind it. Content that spans a table row goes through `Table.PushRowSpanClip` (used
  by `Group` and `Detail`), which widens the cell's clip to the row but keeps the table body's top
  and bottom. Every other clip intersects (`true`); `ui-lint.sh` flags a `false` anywhere, the
  library included.
- **Inside a card, the available height is last frame's.** A card is a child window opened at the
  height it measured last frame, so `ImGui.GetContentRegionAvail().Y` inside it is that old height:
  a table sized from it keeps its first height however tall the window gets. `Hub.FillHeight()`
  measures from what the outermost card sits in; `ui-lint.sh` flags `GetContentRegionAvail().Y` in
  plugins.
- **`ui-lint.sh` sees calls, not layout.** It cannot tell a clipped header, a wobbling row or a
  stacked settings card from a good one. Turn on the theme editor's **Layout check** and those
  three are outlined in red in game, with the reason on hover. A new check for a new trap goes in
  the component that can see it, through `Hub.Flag` (`Core/LayoutCheck.cs`).

## Before committing UI code

- `tools/ui-lint.sh <plugin dir>` exits 0.
- One `Hub.Primary` per window at most; nothing else solid gold.
- No `ImGui.SameLine()` between components (only `SameLine(0f, 0f)` joining `Hub.Inline` fragments).
- No colour literal, no `ImGui.TextColored`, no `ImGui.Button`, `Checkbox`, `Combo`, `BeginTable`,
  `BeginTabBar` or `CollapsingHeader` in plugin code.
- No "…" or "−" in any string.
- Every container and table id is unique in its window.
- A settings description (`s.Row`'s second argument) is one short sentence; the rest is `help`.
- A tooltip whose text is not a single interpolated string sits inside `if (Hub.TipDue())`.
- In game with Layout check on (theme editor), nothing is outlined in red on any page.
- The window was dragged to its minimum size and back in game, at Comfortable and Dense.

## Files

| File | Holds |
|---|---|
| `Core/Hub.cs` | `Init`, `Dispose`, `Tone`, colour maths |
| `Core/Palette.cs` | every colour, overrides, hex parsing |
| `Core/Tokens.cs` | `Space`, `Radius`, `RowHeight`, `Density` |
| `Core/Theme.cs` | the ImGui style push, `Attention`, `FocusGlow` |
| `Core/ThemeStore.cs` | the shared settings file |
| `Core/Fonts.cs` | the Jupiter title faces and the Axis figure face |
| `Core/Anim.cs`, `Core/Interact.cs`, `Core/Draw.cs` | easing; `Interact`, `Next` and `Place`; draw primitives and the XivHub mark (`Draw.Mark`) |
| `Core/LayoutCheck.cs` | the Layout check switch and `Flag`, the red outline a component draws for a trap it sees |
| `Components/Buttons.cs`, `Menus.cs` | buttons, `Menu`, `Confirm` |
| `Components/Controls.cs` | switches, boxes, chips, `Select`, `Slider`, `Search`, `Field`, `SettingsGroup` |
| `Components/Text.cs`, `Lists.cs` | text, badges, pills, links, `Facts`, `ListItem`, `Empty` |
| `Components/Layout.cs`, `Arrange.cs`, `Navigation.cs` | headers, cards, folds, `Grid`, `Stat`; `Columns`, `Row`, `Stack`, `Scroll`; `Tabs`, `Shell` |
| `Components/Table.cs`, `Feedback.cs` | `Table`; `Notice`, `Progress`, `Spinner` |
| `Components/ThemeEditor.cs`, `Gallery.cs`, `GalleryPatterns.cs` | the settings page and the gallery |
