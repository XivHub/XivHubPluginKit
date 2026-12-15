#!/usr/bin/env bash
# Flags raw ImGui calls a plugin should make through the XivHub UI library (UI/STYLE-GUIDE.md), and
# the two glyphs the game font draws wrong. Code under UI/ (the library itself) is exempt from the
# call rules; a line ending in "// ui-lint: allow" is exempt from every rule (a layout grid that
# genuinely wants a raw table, for one).
#
# Usage: tools/ui-lint.sh <plugin dir>
# Prints "file:line: message" for each hit, then a count per rule; exits 1 if anything was found.
set -euo pipefail

dir="${1:?usage: ui-lint.sh <plugin dir>}"
dir="${dir%/}"
[[ -d "$dir" ]] || { echo "ui-lint.sh: no such directory: $dir" >&2; exit 2; }

# One rule per line: <grep -P pattern> TAB <message>. Call rules apply outside UI/ only.
call_rules=$(cat <<'EOF'
ImGui\.TextColored\(	coloured text that does not wrap; use Hub.Text (Hub.Inline for a SameLine fragment)
ImGui\.(Small)?Button\(	use Hub.Primary / Secondary / Quiet / Danger / SmallButton / IconButton
ImGui\.Checkbox\(	use Hub.Checkbox, or Hub.Switch for a setting that applies at once
ImGui\.(BeginTable\(|TableSetupColumn\()|ImRaii\.Table\(	use Hub.Table with Hub.Column
ImGui\.BeginTabBar\(|ImRaii\.TabBar\(	use Hub.Tabs, or Hub.Shell for a window's pages
ImGui\.CollapsingHeader\(	use Hub.Collapsible
ImGui\.Combo\(|ImGui\.BeginCombo\(	use Hub.Select
ImGui\.Slider(Float|Int)\d?\(	use Hub.Slider
ImGui\.SameLine\((?!\s*0f?\s*,\s*0f?\s*\))	between components use Hub.Next or Hub.Row; only SameLine(0f, 0f) joining Hub.Inline fragments stays
ImGui\.ProgressBar\(	use Hub.Progress
ImGui\.TextDisabled\(	use Hub.Text(text, Hub.Tone.Muted)
ImGui\.SetTooltip\(|ImGui\.BeginTooltip\(|ImRaii\.Tooltip\(	use Hub.Tip or t.Tip: they wait Hub.TipDelay and build an interpolated text only when it shows
ImGui\.PushStyleColor\(|ImRaii\.PushColor\(	colour comes from Hub.Palette through a component, not a push
new Vector4\(\s*[0-9.]+f?\s*,	a colour literal; name it in Hub.Palette
GetContentRegionAvail\(\)\.Y	size a fill with Hub.FillHeight: inside a Hub.Card the available height is the card's height from last frame, so the block never grows
EOF
)

# Apply everywhere, the library included.
clip_rules=$(cat <<'EOF'
PushClipRect\([^;]*,\s*false\s*\)	a clip pushed without intersecting replaces the window's and table's clip, so anything scrolled out draws over the window; pass true, or span a table row with Hub.Table's Group or Detail
EOF
)

glyph_rules=$(cat <<'EOF'
"[^"]*\x{2026}[^"]*"	U+2026 renders as three spaced dots in the game font; end with a full stop
"[^"]*\x{2212}[^"]*"	U+2212 renders as "=" in the game font; use ASCII "-"
EOF
)

declare -A counts=()
hits=0

check() { # file, rules
  local f="$1" rules="$2" pattern message line lineno content
  while IFS=$'\t' read -r pattern message; do
    [[ -z "$pattern" ]] && continue
    while IFS= read -r line; do
      lineno="${line%%:*}"
      content="${line#*:}"
      [[ "$content" =~ //\ ui-lint:\ allow[[:space:]]*$ ]] && continue
      [[ "${content#"${content%%[![:space:]]*}"}" == //* ]] && continue
      echo "$f:$lineno: $message"
      counts["$message"]=$(( ${counts["$message"]:-0} + 1 ))
      hits=$((hits + 1))
    done < <(grep -nP "$pattern" "$f" || true)
  done <<< "$rules"
}

while IFS= read -r -d '' f; do
  rel="${f#"$dir"/}"
  if [[ "$rel" != UI/* && "$rel" != */UI/* ]]; then
    check "$f" "$call_rules"
  fi
  check "$f" "$clip_rules"
  check "$f" "$glyph_rules"
done < <(find "$dir" \( -path '*/bin/*' -o -path '*/obj/*' \) -prune -o -type f -name '*.cs' -print0)

echo "---"
for message in "${!counts[@]}"; do
  echo "${counts[$message]}  $message"
done
echo "$hits total"
[[ "$hits" -eq 0 ]]
