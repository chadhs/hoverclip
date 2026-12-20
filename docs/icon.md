# HoverPop icon

<img src="../macos/Resources/HoverPop.svg" alt="A mint bar hovering above an angled highlight" width="180">

The [SVG](../macos/Resources/HoverPop.svg) uses two mint shapes on an ink background. The upper bar points to the highlight below it.

Run `make` after changing the SVG. macOS renders each icon size with `sips` and packages them with `iconutil`. Inspect the results in `build/HoverPop.iconset`.

The [menu bar icon](../macos/Sources/HoverPop/MenuIcon.swift) draws the same shapes on an 18-point grid. AppKit tints the template for light and dark menu bars.
