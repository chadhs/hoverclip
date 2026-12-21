#!/bin/bash
set -euo pipefail
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
export HOME="$work/home with spaces"
plugins="$HOME/.config/omarchy/plugins"
id=io.github.chadhs.hoverpop
target="$plugins/$id"
other="$plugins/io.github.jondkinney.omapop"
mkdir -p "$other" "$target"
echo original > "$other/engine.lua"
if bash hoverpop-plugin install "build/$id" 2>/dev/null; then exit 1; fi
rmdir "$target"
# Simulate upgrading from an earlier release that shipped hoverpop-helper.
mkdir -p "$target"
touch "$target/.hoverpop-local" "$target/hoverpop-helper"
for _ in 1 2; do bash hoverpop-plugin install "build/$id"; done
diff -r -x .hoverpop-local "build/$id" "$target"
[[ ! -e $target/hoverpop-helper ]]
omarchy plugin validate "$target"
bash hoverpop-plugin uninstall
bash hoverpop-plugin uninstall
[[ ! -e $target && $(cat "$other/engine.lua") == original ]]
bash hoverpop-plugin install "build/$id"
touch "$target/user-file"
bash hoverpop-plugin uninstall
[[ -f "$target/user-file" && ! -e "$target/manifest.json" ]]
echo "isolated installer tests passed"
