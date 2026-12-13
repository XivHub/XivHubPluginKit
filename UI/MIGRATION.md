# Migrating a plugin to the Hub UI library

Steps for moving one XivHub plugin from the removed theme helpers (`HubStyle`, `HubColors`,
`HubText`, `HubTable`, `HubTabs`, `HubButton`, `HubWindow`, `HubThemeConfigService`,
`HubThemeEditor`) and raw ImGui calls to `Hub`. Follow them in order, one plugin at a time. A plugin
that still links the removed files does not build, so a half-done migration has to be finished, not
left.

Read before starting:

- `UI/STYLE-GUIDE.md`: the rules, every component, containers, tables.
- `UI/Components/GalleryPatterns.cs`: the Run, Settings, Browse, Library and Messages screens, built
  with the library. Copy structure from there rather than inventing it.
- The plugin's own `CLAUDE.md` and `docs/WORKING-NOTES.md`, for its build, publish and in-game
  check conventions.

## 1. Take stock

Run these from the plugin repo root and keep the output; step 6 compares against it.

```bash
~/dev/XivHubPluginKit/tools/ui-lint.sh . > /tmp/ui-lint-before.txt; tail -15 /tmp/ui-lint-before.txt
grep -rnoE 'Hub(Style|Colors|Text|Table|Tabs|Button|Window|ThemeEditor|ThemeConfigService)\.[A-Za-z]+' --include=*.cs . \
  | grep -v '/obj/' | awk -F: '{print $NF}' | sort | uniq -c | sort -rn
grep -rln 'class .* : Window' --include=*.cs . | grep -v '/obj/'
```

From the last list, classify every window. The kind decides its layout in step 4.

| Kind | How to recognise it |
|---|---|
| Main window | opened by `OpenMainUi` or the plugin's command; usually has a tab bar |
| Config window | opened by `OpenConfigUi`; checkboxes, sliders, the theme editor |
| Tool window | a secondary window for one job (a shopping list, a library, a text pane) |
| Overlay | `NoDecoration`/`NoInputs`, drawn over the game or inside another plugin's window |

## 2. Link the library

In the plugin csproj, delete every `<Compile Include>` line pointing into `XivHubPluginKit\UI\` and
add the one wildcard line in their place:

```xml
<Compile Include="..\..\XivHubPluginKit\UI\**\*.cs" LinkBase="Kit\UI" />
```

Keep the plugin's other kit links (`KitServices.cs`, `DevTelemetry.cs`, `Inventory/…`) as they are.

## 3. Wire it

In the plugin class, replace the theme service and its three calls:

```csharp
// before
_theme = new HubThemeConfigService(PluginInterface.GetPluginConfigDirectory(), (m, e) => Log.Warning(e, m));
HubStyle.Init(_theme);
HubStyle.Push(); try { WindowSystem.Draw(); } finally { HubStyle.Pop(); }
HubThemeEditor.Draw(_theme);

// after
Hub.Init(PluginInterface.UiBuilder, PluginInterface.GetPluginConfigDirectory(), (m, e) => Log.Warning(e, m));
Hub.Theme.Push(); try { WindowSystem.Draw(); } finally { Hub.Theme.Pop(); }
Hub.ThemeEditor();
// and in Dispose(), after the windows are removed:
Hub.Dispose();
```

Delete the `HubThemeConfigService` field and any code that passed it around. Add
`using XivHubPluginKit.UI;` where `Hub` is used. The settings file moves from `XivHub/ui-theme.json`
to `XivHub/ui.json`; the old file is ignored, and nothing needs to read it.

## 4. Lay out each window

Pick the layout from the window kind, then rebuild the window's `Draw` around it. Keep the plugin's
logic (what a button does, what a table holds) and change only how it is drawn.

### Main window

- Make the root `Hub.Shell`: one `Hub.NavItem` per top-level tab, in the same order, each with a
  FontAwesome icon. A count the tab label carried ("Restock (12)") becomes `NavItem.Badge` when it
  means "needs attention", and stays in the page otherwise.
- Call `Hub.Theme.FocusGlow()` first in `Draw`.
- Set `SizeConstraints.MinimumSize` to at least `(420, 360)`.
- Each page starts with `Hub.PageHeader(title, one line on what the page is for)`.
- Nested tab bars inside a page become `Hub.Tabs`, drawing the page for the selected index after it.
- If the plugin has a config window, add a last page, `new(FontAwesomeIcon.Cog, "Settings")`, move
  the config content there (see "Config window") and make `OpenConfigUi` open the main window on
  that page. Then delete the config window class.

### Config window

Kept only in a plugin without a main window. Wherever the content ends up:

- Group the settings by what they affect, one `Hub.SettingsGroup` per group, side by side in
  `Hub.Columns(id, Track.Settings(), Track.Settings())` when there are two or more groups. Pass a
  group's `controlWidth` to its `Track.Settings` too, so the columns stack before the rows do.
- Each setting is one call that owns its control: `s.Switch` for on/off, `s.Slider` for a range,
  `s.Choice` for one of a few, `s.Number` for a typed number, `s.Input` for text (true when the field
  is left, so a half-typed URL is never saved), `s.Action` for a button. "What it does" is one short
  sentence; the rest of a tooltip that explained the setting goes in `help`, behind a "?".
- Make the plugin's `Configuration` values public fields, not auto-properties, so a setting is one
  line: `if (s.Switch("Dry run", "Buy nothing.", ref cfg.DryRun)) cfg.Save();`. Newtonsoft saves
  fields the same way; `Version` stays a property, which `IPluginConfiguration` requires.
  A plugin whose release build renames members (an obfuscator) must keep the config classes' field names
  out of the renaming before it ships this change: the saved config is keyed by member name, and a renamed
  field loads as a default that Dalamud then saves over the user's settings.
- Developer settings (devlog, debug toggles) go in their own group, last, titled "Developer".
- `Hub.ThemeEditor()` goes in a `Hub.Collapsible("appearance", "Appearance")` at the end.
- Save on change, the way the plugin already does; do not add Save/Cancel buttons.

### Tool window

Match it to a pattern in `GalleryPatterns.cs`: a list with a detail pane is the Library pattern
(`Columns(Track.Fixed(260), Track.Fr(1))`), a collection with filters is Browse, a job with progress
is Run. Two text panes side by side (an input and an output) are `Hub.Columns` with two `Fr` tracks.

### Overlay

Leave its layout alone. Replace only colours (`Hub.Palette`, `Hub.Tone`) and text calls. An overlay
drawn inside another plugin's window keeps that plugin's style; do not push the theme there.

### Inside any window

- A status line plus a run button becomes the Run pattern: a `Card` with a
  `Row(Justify.Between)` holding the title and a `Badge`, then the Start/Pause/Stop buttons.
- A block of `label: value` lines (often aligned with `SameLine(110)`) becomes `Hub.Facts`.
- A coloured banner with a button next to it becomes `Hub.Notice(tone, text, action)`.
- A confirm modal or an inline "Really? Yes/No" swap becomes `Hub.Confirm(label, question)`.
- A row's popup of extra actions becomes `Hub.Menu`, drawn while
  `t.RowHovered || Hub.MenuOpen(id)`.
- A list of `Selectable`s in a fixed-width child becomes `Hub.ListItem`s in a `Hub.Scroll`.
- Buttons in a line become a `Hub.Row` (`Justify.End` for a dialog's actions, `Between` for a
  toolbar), or `Hub.Next()` between them.
- An empty list or a page with no data yet gets `Hub.Empty(icon, title, what fills it, action)`.
- One `Hub.Primary` per window: the action the window exists for. Every other button that used
  `HubStyle.Primary()` becomes `Hub.Secondary`.

## 5. Replace the calls

Work file by file. The left column is what `grep` found in step 1; use the right column.

### Removed helpers

| Before | After |
|---|---|
| `HubStyle.Good` / `Warn` / `Bad` / `Info` / `Muted` / `Faint` / `Text` | `Hub.Palette.Good` / `Warn` / `Bad` / `Info` / `Muted` / `Faint` / `Text` when a colour is needed for drawing; `Hub.Tone.X` when passing to a component |
| `HubStyle.Accent` | `Hub.Palette.Gold` |
| `HubStyle.Ground` / `WindowBg` / `ChildBg` / `Surface` / `FrameBg` / `Hovered` / `Selected` | `Hub.Palette.Ground` / `Window` / `Sunken` / `Surface` / `Raised` / `Hover` / `Active` |
| `using (HubStyle.Primary()) if (ImGui.Button(label))` | `if (Hub.Primary(label))` |
| `HubStyle.Attention(pulse)` | `Hub.Theme.Attention(pulse)` |
| `HubStyle.Enabled` | `Hub.Theme.Enabled` |
| `HubStyle.Resolve`, `Colors`, `Floats`, `Vectors`, `InPrimary` | delete the code using them; a custom theme editor becomes `Hub.ThemeEditor()` |
| `HubText.Good(t)` / `Warn` / `Bad` / `Info` / `Muted` / `Faint` | `Hub.Text(t, Hub.Tone.Good)` / `Warn` / `Bad` / `Info` / `Muted` / `Muted` |
| `HubText.Accent(t)` | `Hub.Text(t, Hub.Tone.Gold)`, or `Hub.Section(t)` when it is a heading |
| `HubText.Colored(color, t)` | `Hub.Text(t, tone)` for the tone the colour meant |
| `HubText.Inline(color, t)` | `Hub.Inline(t, tone)` |
| `HubText.Section(title)` | `Hub.Section(title)` |
| `HubButton.Draw(label)` | `Hub.Secondary(label)` |
| `HubButton.Small(label)` | `Hub.SmallButton(label)` |
| `HubTabs.Begin(id)` … `ImGui.BeginTabItem` … `HubTabs.End()` | `Hub.Shell` for a main window's root; `Hub.Tabs(id, labels, ref index)` inside a page, then `switch (index)` |
| `HubTable.*` | see "Tables" below |
| `HubWindow.FitHeight(this)` | `Flags |= ImGuiWindowFlags.AlwaysAutoResize` when the window has no child that fills its height; otherwise a `SizeConstraints` maximum |

### Raw ImGui

| Before | After |
|---|---|
| `ImGui.TextColored(c, t)` | `Hub.Text(t, tone)` |
| `if (ImGui.IsItemHovered()) ImGui.SetTooltip(…)` | `Hub.Tip($"…")` after the item, `t.Tip($"…")` after a table cell; no hover check |
| `ImGui.TextDisabled(t)` | `Hub.Text(t, Hub.Tone.Muted)` |
| `ImGui.TextWrapped(t)` | `Hub.Text(t)` |
| `ImGui.Button(l)` | `Hub.Secondary(l)`, or `Hub.Primary(l)` for the window's one main action, `Hub.Danger(l)` for a destructive one, `Hub.Quiet(l)` beside others |
| `ImGui.SmallButton(l)` | `Hub.SmallButton(l)` |
| an icon `ImGui.Button` with `PushFont(IconFont)` | `Hub.IconButton(id, icon, tooltip)` |
| `ImGui.Checkbox(l, ref v)` | `Hub.Switch(l, ref v)` for a setting, `Hub.Checkbox(l, ref v)` in a form or table row |
| `ImGui.RadioButton` | `Hub.Radio(l, selected)` |
| `ImGui.Combo` / `BeginCombo` | `Hub.Select(id, options, ref index)`; for two to four options `Hub.Segmented` |
| `ImGui.SliderFloat(l, ref v, a, b)` | `Hub.Slider(id, ref v, a, b, format, suffix)` |
| `ImGui.SliderInt(l, ref i, a, b)` | a `float` copy: `float f = i; if (Hub.Slider(id, ref f, a, b)) i = (int)MathF.Round(f);` |
| `ImGui.InputText…` with a label to its right | `Hub.Field(label, help)` then the input with a `##id` label |
| `ImGui.CollapsingHeader(t)` | `using (var f = Hub.Collapsible(id, t)) if (f.Open) { … }` |
| `ImGui.Separator()` | `Hub.Divider()`, or nothing where a `Section` or `Card` already separates |
| `ImGui.ProgressBar(f, size, overlay)` | `Hub.Progress(f, label, figure)` |
| `ImGui.SameLine()` between components | `Hub.Next()`, or put them in a `Hub.Row` |
| `ImGui.SameLine(x)` to line up values | `Hub.Facts` |
| `BeginPopupModal` confirm | `Hub.Confirm(label, question)` |
| `ImGui.Selectable` list | `Hub.ListItem` |
| `ImGui.BeginChild(id, new(0, px))` for a scrolling list | `Hub.Scroll(id, Hub.Px(px))` |
| `ImGui.PushStyleColor` / `new Vector4(…)` colours | `Hub.Palette` and `Hub.Tone`; a colour that is domain colour (card felt, a category legend) stays local, in one place in the plugin |
| fixed pixel numbers (`SameLine(110)`, `new Vector2(260, 0)`) | containers, `Hub.Px(n)` and `Hub.Space` |
| "…" or "−" in a string | a full stop, or "-" |

### Tables

`Hub.Table` declares its columns once and fills rows cell by cell; there is no
`TableNextRow`/`TableNextColumn` in plugin code.

```csharp
// before
if (HubTable.Begin("sell", 4))
{
    HubTable.Icon("##icon", 24);
    HubTable.Stretch("Item");
    HubTable.Fit("Qty");
    HubTable.Fit("Price");
    ImGui.TableHeadersRow();
    foreach (var r in rows)
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn(); DrawIcon(r);
        ImGui.TableNextColumn(); HubTable.Cell(r.Name);
        ImGui.TableNextColumn(); HubTable.Number(r.Qty.ToString());
        ImGui.TableNextColumn(); HubTable.Cell(r.Cheap ? HubStyle.Good : HubStyle.Text, r.Price.ToString("N0"));
    }
    HubTable.End();
}

// after
Hub.Column[] columns = [Hub.Column.Fixed(28f), Hub.Column.Stretch("Item"), Hub.Column.Number("Qty"), Hub.Column.Number("Price")];
using (Hub.Card("sellcard", padding: Hub.Space.Sm))
{
    using var t = Hub.Table("sell", columns);
    if (t.Open)
    {
        foreach (var r in rows)
        {
            t.Row();
            if (t.Cell()) DrawIcon(r);
            t.Text(r.Name);
            t.Number(r.Qty.ToString(CultureInfo.InvariantCulture));
            t.Number(r.Price.ToString("N0", CultureInfo.InvariantCulture), r.Cheap ? Hub.Tone.Good : Hub.Tone.Default);
        }
    }
}
```

| Before | After |
|---|---|
| `HubTable.Begin(id, n, size, extra)` | `using var t = Hub.Table(id, columns, rowSize, height: size.Y)` |
| `HubTable.Stretch(name, weight)` | `Hub.Column.Stretch(name, weight)` |
| `HubTable.Fit(name)` | `Hub.Column.Fit(name)`, or `Hub.Column.Number(name)` for figures |
| `HubTable.Icon(id, size)` | `Hub.Column.Fixed(size)` |
| `HubTable.Widget(name, width)` | `Hub.Column.Fixed(width, name)` |
| `HubTable.Cell(t)` / `Cell(color, t)` | `t.Text(text)` / `t.Text(text, tone)` |
| `HubTable.Number(t)` | `t.Number(text)` |
| `HubTable.Wrapped(color, t)` | `t.Text(text, tone)`; text that needs several lines goes in `t.Detail` or a tooltip |
| a widget in a cell | `if (t.Cell()) Hub.Checkbox(…)` (any frame-height widget) |
| `HubTable.BeginGrid(id, n)` | `Hub.Grid(id, n, minCellWidth)` |
| a CollapsingHeader per group, each with its own table | one table with `t.Group(label, meta)` rows |
| `ImGuiTableFlags.Sortable` and sort specs | always sortable: read `t.SortChanged`, `t.SortColumn`, `t.SortAscending` |
| a table with more than 6 columns | give the least important columns `with { HideBelow = … }` |
| `Hideable` / `Reorderable` columns | not supported: stop and ask (see "Stop and ask") |

Put a data table inside a `Hub.Card` with `padding: Hub.Space.Sm`. Pick `RowSize.Tall` when the
name column shows a second line (`t.Text(name, note)`).

## 6. Check

1. Build the plugin with its usual command (the plugin's `CLAUDE.md`). Fix errors; there must be no
   new warnings.
2. `~/dev/XivHubPluginKit/tools/ui-lint.sh .` must report 0. A line that has to stay raw (a domain
   view drawn by hand) gets `// ui-lint: allow` at its end, and only then.
3. Read each changed window's `Draw` once more against the style guide's "Before committing UI code"
   list.
4. Write the in-game checks into the plugin's `docs/WORKING-NOTES.md`: every window opened, every
   page visited, the window dragged to its minimum size and back, at Comfortable and Dense density,
   and each action that changed layout clicked once, with the theme editor's Layout check on and
   nothing outlined in red. The migration is not done until Edgar has run them.

## 7. Ship

- Update the plugin's own docs in the same commit: in its `CLAUDE.md`, `AGENTS.md` and `docs/`,
  replace every mention of `THEME.md`, `theme-lint.sh`, `HubStyle`, `HubText`, `HubTable` or
  `HubThemeConfigService` with the `Hub` equivalent or a pointer to `UI/STYLE-GUIDE.md`
  (`grep -rn 'THEME.md\|theme-lint\|HubStyle\|HubText\|HubTable' --include=*.md .`).
- Bump `<Version>` in the csproj, and add a changelog line ("New look: XivHub UI library") if the
  plugin keeps a changelog.
- Commit the plugin on its own, after the build and the lint pass. One plugin per commit.
- Publish with the plugin's usual command (`./publish.sh` or `publish-plugin`) once the build, tests
  and lint pass: publishing is the only way a build reaches the game, so the in-game checks from
  step 6 run on the published build. What they find ships as a patch bump.

## Stop and ask

Stop and ask Edgar before going on when:

- A table needs columns the player can hide or reorder. The answer is an option on `Hub.Table`,
  which is a kit change, not a plugin one.
- A view is drawn by hand for its domain (a card table's felt, a timeline, mahjong tiles, a frame
  graph). Keep it, change only its chrome colours, and ask whether its look should change.
- The plugin has two actions that each look like the window's primary one.
- A component the window needs does not exist. Add it to the library first, following "Adding a
  component" in the style guide, rather than drawing it inside the plugin.
