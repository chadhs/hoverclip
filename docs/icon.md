# HoverClip icon

<img src="../Resources/HoverClip.svg" alt="A white toolbar above Aa on a mint selection" width="180">

The [SVG](../Resources/HoverClip.svg) has three groups for the toolbar, selection, and letters. The letters are paths so the artwork renders consistently without any installed fonts.

Run `make` after changing the SVG. macOS renders each icon size with `sips` and packages them with `iconutil`. Inspect the results in `build/HoverClip.iconset`.

The [menu bar icon](../Sources/HoverClip/MenuIcon.swift) uses an 18-point AppKit template. The letters and dots are transparent so macOS can tint the mark for light and dark menu bars.
