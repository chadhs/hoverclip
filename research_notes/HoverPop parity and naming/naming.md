# HoverPop naming research

We chose **HoverPop** after evaluating the initial shortlist below. See the [decision and availability checks](../../reports/HoverPop%20parity%20and%20naming.md#naming-decision).

## Initial shortlist

Four distinctive candidates survived preliminary checks across exact web search, GitHub, Homebrew (7,946 casks and 8,797 formulae), and the Apple Mac/iOS App Store: **TextLedge** (recommended), **CaretBar**, **LinePerch**, and **PluckBar**. Ten other plausible candidates (`TextBar`, `FloatBar`, `HoverBar`, `GlintBar`, `TextVane`, `TextPerch`, `TextCue`, `SpanBar`, `MarkPerch`, `NibBar`) were eliminated due to direct software, App Store, Homebrew, or web-product conflicts. None of the surviving candidates are claimed to be legally cleared or available for trademark registration.

### Cited Findings

#### Surviving Finalists (Ranked)

##### 1. **TextLedge**
- **Rationale:** Directly evokes the product's core UI and existing icon ("a floating bar above an angled highlight") — a small architectural ledge that appears over selected text — without reusing the crowded `-Clip` suffix or implying a clipboard manager — [HoverPop README.md](../../README.md#L1-L7)
- **Direct Conflict Evidence:**
  - **Web:** Exact-phrase search `"TextLedge"` returned no mainstream product, brand, or software utility — [Google Search (`"TextLedge"`)](https://www.google.com/search?q=%22TextLedge%22)
  - **GitHub:** 0 exact repository matches (1 partial-word match `Sreehari-M-dev/textledger`, 0 stars) — [GitHub Search API (`TextLedge in:name`)](https://api.github.com/search/repositories?q=TextLedge+in:name&per_page=5); [GitHub Repo Search UI](https://github.com/search?q=TextLedge&type=repositories)
  - **Homebrew:** No matching cask or formula (`404` / absent from full cask and formula indices) — [Homebrew Cask API](https://formulae.brew.sh/api/cask/textledge.json); [Homebrew Formula API](https://formulae.brew.sh/api/formula/textledge.json)
  - **Apple App Store:** 0 exact matches in Mac or iOS listings — [iTunes Search API (macOS)](https://itunes.apple.com/search?term=TextLedge&entity=macSoftware&limit=5); [iTunes Search API (iOS)](https://itunes.apple.com/search?term=TextLedge&entity=software&limit=5)
- **Risks:** Slight visual proximity to the word "ledger" (as seen in `textledger`), and "ledge" is a subtle spatial metaphor that relies on the tagline/icon to immediately communicate "toolbar."

##### 2. **CaretBar**
- **Rationale:** Crisp, two-syllable, unmistakably macOS-native and text-editing oriented; pairs a well-known text-editing term ("caret") with "bar" to signal a lightweight floating toolbar.
- **Direct Conflict Evidence:**
  - **Web:** Exact-phrase search `"CaretBar"` returned no competing product or app; results only discuss generic cursor/UI concepts ("caret" blinking insertion cursor, CSS/React typing cursor animations) — [Google Search (`"CaretBar"`)](https://www.google.com/search?q=%22CaretBar%22)
  - **GitHub:** 0 repositories matching `CaretBar in:name` — [GitHub Search API (`CaretBar in:name`)](https://api.github.com/search/repositories?q=CaretBar+in:name&per_page=5); [GitHub Repo Search UI](https://github.com/search?q=CaretBar&type=repositories)
  - **Homebrew:** No matching cask or formula — [Homebrew Cask API](https://formulae.brew.sh/api/cask/caretbar.json); [Homebrew Formula API](https://formulae.brew.sh/api/formula/caretbar.json)
  - **Apple App Store:** 0 exact matches in Mac or iOS listings — [iTunes Search API (macOS)](https://itunes.apple.com/search?term=CaretBar&entity=macSoftware&limit=5); [iTunes Search API (iOS)](https://itunes.apple.com/search?term=CaretBar&entity=software&limit=5)
- **Risks:** Technical semantic mismatch — a "caret" specifically denotes the blinking insertion point rather than a highlighted text selection, and the app does not trigger on keyboard-only caret movement — [HoverPop README.md](../../README.md#L53). Also prone to phonetic confusion with "carrot."

##### 3. **LinePerch**
- **Rationale:** Evokes a lightweight bar that "perches" right above a selected line of text; pairs cleanly with the existing angled-highlight icon and avoids both `-Clip` and generic `-Bar` crowding.
- **Direct Conflict Evidence:**
  - **Web:** Exact-phrase search `"LinePerch"` returned no software products; results only relate to unrelated fishing gear ("Savage Gear 4D Line-Thru Perch" lure and perch fishing line) — [Google Search (`"LinePerch"`)](https://www.google.com/search?q=%22LinePerch%22)
  - **GitHub:** 0 repositories matching `LinePerch in:name` — [GitHub Search API (`LinePerch in:name`)](https://api.github.com/search/repositories?q=LinePerch+in:name&per_page=5); [GitHub Repo Search UI](https://github.com/search?q=LinePerch&type=repositories)
  - **Homebrew:** No matching cask or formula — [Homebrew Cask API](https://formulae.brew.sh/api/cask/lineperch.json); [Homebrew Formula API](https://formulae.brew.sh/api/formula/lineperch.json)
  - **Apple App Store:** 0 exact matches in Mac or iOS listings — [iTunes Search API (macOS)](https://itunes.apple.com/search?term=LinePerch&entity=macSoftware&limit=5); [iTunes Search API (iOS)](https://itunes.apple.com/search?term=LinePerch&entity=software&limit=5)
- **Risks:** Unrelated fishing-lure search noise ("line-thru perch") for loose queries; "Line" could slightly imply single-line text only or evoke the LINE messaging app in Asian markets.

##### 4. **PluckBar**
- **Rationale:** Tactile, action-oriented name suggesting "plucking" a quick action (open link, search, cut/copy/paste) right off selected text; short, punchy, and easy to pronounce.
- **Direct Conflict Evidence:**
  - **Web:** Exact-phrase search `"PluckBar"` returned no software products; results only reference unrelated restaurants ("Pluck Wine Bar" in New Orleans and "Pluckers Wing Bar") — [Google Search (`"PluckBar"`)](https://www.google.com/search?q=%22PluckBar%22)
  - **GitHub:** No public repositories or matching results found via `site:github.com "PluckBar"` (GitHub Search API call was rate-limited with HTTP 403; see Gaps) — [Google Search (`site:github.com "PluckBar"`)](https://www.google.com/search?q=site:github.com+%22PluckBar%22); [GitHub Repo Search UI](https://github.com/search?q=PluckBar&type=repositories)
  - **Homebrew:** No matching cask or formula — [Homebrew Cask API](https://formulae.brew.sh/api/cask/pluckbar.json); [Homebrew Formula API](https://formulae.brew.sh/api/formula/pluckbar.json)
  - **Apple App Store:** 0 exact matches in Mac or iOS listings — [iTunes Search API (macOS)](https://itunes.apple.com/search?term=PluckBar&entity=macSoftware&limit=5); [iTunes Search API (iOS)](https://itunes.apple.com/search?term=PluckBar&entity=software&limit=5)
- **Risks:** Less immediately self-explanatory as a text-selection tool than `TextLedge` or `CaretBar`; restaurant-name bleed for loose queries containing "pluck" and "bar."

#### Rejected Candidates (Direct Conflict Evidence)
- **TextBar** — Rejected: Existing macOS menu-bar utility in Homebrew Cask (`textbar`, "Add any text to menu bar") — [Homebrew Cask API (`textbar`)](https://formulae.brew.sh/api/cask/textbar.json); [TextBar homepage](http://richsomerfield.com/apps/textbar/)
- **FloatBar** — Rejected: Existing Apple App Store app `FloatBar Timer` — [FloatBar Timer on Apple App Store](https://apps.apple.com/us/app/floatbar-timer/id6822150557?uo=4)
- **HoverBar** — Rejected: 11 GitHub repositories including `anzye2016/hoverbar` (a translucent floating desktop monitor bar above the Windows taskbar) — [GitHub Search API (`HoverBar in:name`)](https://api.github.com/search/repositories?q=HoverBar+in:name&per_page=5); [anzye2016/hoverbar](https://github.com/anzye2016/hoverbar)
- **GlintBar** — Rejected: 5 GitHub repositories including a macOS bar utility `ace-of-aces/GlintBar` ("A Liquid Glass Touch Bar for macOS 26 and later") and Windows taskbar docks `candiesdoodle/glintbar` (39 stars) and `paone9/GlintBar` (7 stars) — [GitHub Search API (`GlintBar in:name`)](https://api.github.com/search/repositories?q=GlintBar+in:name&per_page=5); [ace-of-aces/GlintBar](https://github.com/ace-of-aces/GlintBar); [candiesdoodle/glintbar](https://github.com/candiesdoodle/glintbar)
- **TextVane** — Rejected: Existing Apple App Store app `Textvane: Text Message Export` — [Textvane on Apple App Store](https://apps.apple.com/us/app/textvane-text-message-export/id6842878010?uo=4)
- **TextPerch** — Rejected: Active web text-utility suite at `textperch.com` (~25 browser writing and text-formatting tools) — [Google Search (`"TextPerch"`)](https://www.google.com/search?q=%22TextPerch%22)
- **TextCue** — Rejected: Direct functional conflict with an existing Chrome extension named **TextCue** (select text on any webpage and send to an API/AI model in a popup), plus `tonuafsar-commits/textcue-ai-premiere-pro` on GitHub and Video.js `textCues` — [Google Search (`"TextCue"`)](https://www.google.com/search?q=%22TextCue%22); [GitHub Search API (`TextCue in:name`)](https://api.github.com/search/repositories?q=TextCue+in:name&per_page=5)
- **SpanBar** — Rejected: Active productivity workbench app at `spanbar.app`, plus "Spann Bar" fitness equipment and `wiebe-xyz/spanbarn` on GitHub — [Google Search (`"SpanBar"`)](https://www.google.com/search?q=%22SpanBar%22); [GitHub Search API (`SpanBar in:name`)](https://api.github.com/search/repositories?q=SpanBar+in:name&per_page=5)
- **MarkPerch** — Rejected: Existing GitHub browser extension `soloshow-labs/markperch-chrome-extension` ("Save Chrome bookmarks into the right folder fast") and prominent public-figure name match ("Mark Perch") — [soloshow-labs/markperch-chrome-extension](https://github.com/soloshow-labs/markperch-chrome-extension); [Google Search (`"MarkPerch"`)](https://www.google.com/search?q=%22MarkPerch%22)
- **NibBar** — Rejected: Established culinary term for cacao-nib chocolate bars and phonetic proximity to French slang (`nibard`) — [Google Search (`"NibBar"`)](https://www.google.com/search?q=%22NibBar%22)

### Inferences
- **Initial favorite:** **TextLedge** offers the cleanest signal-to-noise ratio across all four checked channels (zero software, App Store, Homebrew, or exact GitHub collisions, and zero unrelated commercial noise), while fitting the product's visual identity ("floating bar above an angled highlight") without triggering clipboard-manager confusion.
- **Runner-up trade-offs:** **CaretBar** reads the most immediately like a Mac text utility, but carries a minor technical inaccuracy (caret vs. selection); **LinePerch** is warmer and more distinctive but has minor fishing-lure noise; **PluckBar** is the punchiest action name but least self-descriptive on first glance.
- **Multi-channel verification is essential:** Three candidates (`TextPerch`, `TextCue`, `SpanBar`) passed Homebrew, App Store, and exact GitHub checks cleanly yet had active competing web products (`textperch.com`, Chrome Web Store TextCue, `spanbar.app`) only caught by exact-phrase web search.

### Gaps
- **No legal trademark clearance:** None of `TextLedge`, `CaretBar`, `LinePerch`, or `PluckBar` were searched in USPTO, EUIPO, WIPO, or common-law trademark databases. Before committing to a rename, run formal trademark searches (especially in Nice Class 9 / Class 42) and check domain/handle availability.
- **GitHub API rate limit on `PluckBar`:** Unauthenticated GitHub Search API returned HTTP 403 for `PluckBar in:name`; GitHub clearance for `PluckBar` relies on Google `site:github.com "PluckBar"` rather than the GitHub API directly and should be re-checked via the GitHub search UI link above.
- **Unchecked registries:** Chrome Web Store, Setapp, MacUpdate, npm/PyPI/Swift Package Index, and domain registrars (`.app`, `.com`, `.dev`) were not systematically queried for the four finalists.
- **Additional unchecked Homebrew/iTunes survivors:** Five secondary brainstormed names (`SpanCue`, `GlossBar`, `SelCue`, `SelPerch`, `TextSprig`) passed the automated Homebrew and Apple iTunes batch check with 0 hits, but were not subjected to GitHub or exact-phrase web checks within the research budget.
