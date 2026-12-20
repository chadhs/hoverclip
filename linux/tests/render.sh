#!/bin/bash
# Omarchy only loads the bar entry in its preview. Load the service as an
# unhosted component as well, so it never installs hooks or launches a helper.
set -euo pipefail
output=$(realpath -m "${1:-$(mktemp -d)}")
mkdir -p "$output"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cp -r plugin "$work/sample"
mv "$work/sample/BarWidget.qml" "$work/sample/Indicator.qml"
cat > "$work/sample/BarWidget.qml" <<'QML'
import QtQuick
import qs.Ui

BarWidget {
    id: preview
    implicitWidth: 98
    implicitHeight: 30
    Service { id: service }
    Indicator { height: parent.height; anchors.left: parent.left }
    CopyButton { anchors.right: parent.right; anchors.verticalCenter: parent.verticalCenter }
}
QML
omarchy agent look plugin plugin --out "$output/widget.png"
for palette in solarized-dark solarized-light; do
    home="$work/$palette"
    theme="$home/.local/state/omarchy/current/theme"
    mkdir -p "$theme"
    cp "$HOME/.config/omarchy/themes/$palette/colors.toml" "$theme/"
    HOME="$home" omarchy agent look plugin "$work/sample" --out "$output/$palette.png"
done
