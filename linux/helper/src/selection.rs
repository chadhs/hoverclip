//! No text calls until the entire hit ancestry, range and offset are known.
use dbus::Path;
use std::collections::HashMap;

pub type Object = (String, Path<'static>);
pub type Point = (i32, i32);
pub type Rect = (i32, i32, i32, i32);
pub type Range = (i32, i32);

#[derive(Clone, Copy, PartialEq)]
pub enum GestureKind {
    MultiClick,
    Drag,
    Extend,
}

#[derive(PartialEq)]
pub enum DocumentRange {
    Unsupported,
    Selected {
        owner: Object,
        range: Range,
        start_active: bool,
    },
}

pub struct Gesture {
    pub pid: u32,
    pub kind: GestureKind,
    pub origin: Point,
    pub point: Point,
    pub release: Point,
    pub scale: f64,
}

pub struct Node {
    pub role: String,
    pub attrs: HashMap<String, String>,
    pub text: bool,
    pub document: bool,
}

impl Node {
    fn safe(&self) -> bool {
        // GetRoleName is the non-localized AT-SPI name. Unknown wrappers
        // are inconclusive too, even if a child reports ordinary static text.
        matches!(
            self.role.as_str(),
            "frame"
                | "dialog"
                | "window"
                | "panel"
                | "filler"
                | "scroll pane"
                | "root pane"
                | "layered pane"
                | "page tab"
                | "page tab list"
                | "section"
                | "grouping"
                | "form"
                | "toolbar"
                | "tool bar"
                | "viewport"
                | "split pane"
                | "header"
                | "footer"
                | "combo box"
                | "autocomplete"
                | "list"
                | "list item"
                | "table"
                | "table cell"
                | "table row"
                | "article"
                | "landmark"
                | "internal frame"
                | "embedded"
                | "block quote"
                | "page"
                | "document web"
                | "document text"
                | "document frame"
                | "document email"
                | "paragraph"
                | "heading"
                | "static"
                | "text"
                | "entry"
                | "label"
                | "link"
                | "code"
                | "terminal"
                | "caption"
                | "table column header"
                | "table row header"
                | "content insertion"
                | "content deletion"
        ) && self.attrs.iter().all(|(key, value)| {
            let key = key.to_ascii_lowercase().replace('_', "-");
            let value = value.trim().to_ascii_lowercase().replace('_', "-");
            if [
                "password",
                "protected",
                "sensitive",
                "secret",
                "secure",
                "obscured",
                "masked",
                "hidden-text",
                "concealed",
                "confidential",
                "private",
            ]
            .iter()
            .any(|flag| key.contains(flag) || value.contains(flag))
            {
                return false;
            }
            match key.as_str() {
                "type" | "input-type" | "html-input-type" | "text-input-type" | "text-type"
                | "field-type" | "html-type" => {
                    matches!(
                        value.as_str(),
                        "text" | "search" | "url" | "email" | "tel" | "number" | "textarea"
                    )
                }
                "text-security" | "-webkit-text-security" => value == "none",
                _ => true,
            }
        })
    }

    fn selectable(&self) -> bool {
        matches!(
            self.role.as_str(),
            "document web"
                | "document text"
                | "document frame"
                | "document email"
                | "section"
                | "article"
                | "paragraph"
                | "heading"
                | "static"
                | "text"
                | "entry"
                | "label"
                | "link"
                | "code"
                | "terminal"
                | "caption"
                | "block quote"
                | "list item"
                | "table cell"
        )
    }
}

pub trait Accessibility {
    fn active(&self, pid: u32) -> Option<(Object, bool)>;
    fn child_at(&self, obj: &Object, point: Point) -> Option<Option<Object>>;
    fn parent(&self, obj: &Object) -> Option<Object>;
    fn describe(&self, obj: &Object) -> Option<Node>;
    fn bounds(&self, obj: &Object) -> Option<Rect>;
    fn range(&self, obj: &Object) -> Option<Option<Range>>;
    fn offset(&self, obj: &Object, point: Point) -> Option<i32>;
    fn document_range(&self, document: &Object) -> Option<DocumentRange>;
    fn caret(&self, obj: &Object) -> Option<i32>;
    fn linked_child(&self, obj: &Object, index: i32) -> Option<Object>;
    fn read(&self, obj: &Object, range: Range) -> Option<String>;
    fn extents(&self, obj: &Object, range: Range) -> Option<Rect>;
}

#[derive(PartialEq)]
pub struct Selection {
    window: Object,
    hits: [Object; 2],
    wrappers: Vec<(Object, Range)>,
    document: Option<(Object, DocumentRange)>,
    element: Object,
    range: Range,
    pub text: String,
}

fn contains((x, y, w, h): Rect, (px, py): Point) -> bool {
    (1..=1_000_000).contains(&w)
        && (1..=1_000_000).contains(&h)
        && (x..x.saturating_add(w)).contains(&px)
        && (y..y.saturating_add(h)).contains(&py)
}

impl Gesture {
    fn local(&self, point: Point, scale: f64) -> Point {
        let coord = |p: i32, o: i32| ((p as f64 - o as f64) * scale).round() as i32;
        (coord(point.0, self.origin.0), coord(point.1, self.origin.1))
    }

    fn global(&self, (x, y, w, h): Rect, scale: f64) -> Option<Rect> {
        let logical = |n| (n as f64 / scale).round() as i32;
        let r = (
            logical(x).checked_add(self.origin.0)?,
            logical(y).checked_add(self.origin.1)?,
            logical(w),
            logical(h),
        );
        contains(r, (r.0, r.1)).then_some(r)
    }

    fn near(&self, (x, y, w, h): Rect) -> bool {
        h >= 100
            || [self.point, self.release].iter().any(|&(px, py)| {
                let dx = i64::from(px) - i64::from(x);
                let dy = i64::from(py) - i64::from(y);
                (-32..i64::from(w) + 32).contains(&dx) && (-24..i64::from(h) + 24).contains(&dy)
            })
    }

    fn hit(bus: &impl Accessibility, window: &Object, point: Point) -> Option<Object> {
        let mut leaf = window.clone();
        for _ in 0..64 {
            let Some(child) = bus.child_at(&leaf, point)? else {
                return Some(leaf);
            };
            if child == leaf {
                return Some(leaf);
            }
            if child.0 != window.0 {
                return None;
            }
            leaf = child;
        }
        None
    }

    // Hit-testing can skip ancestors. Check every wrapper on both paths,
    // even if a browser exposes the selection on a shared web document.
    fn path(
        bus: &impl Accessibility,
        window: &Object,
        mut leaf: Object,
    ) -> Option<Vec<(Object, Node)>> {
        let mut path = Vec::new();
        while path.len() < 64 && leaf.0 == window.0 {
            let node = bus.describe(&leaf)?;
            if !node.safe() {
                return None;
            }
            path.push((leaf.clone(), node));
            if &leaf == window {
                return Some(path);
            }
            leaf = bus.parent(&leaf)?;
        }
        None
    }

    // GetOffsetAtPoint reports the character under a click. Either half
    // of the adjacent characters can resolve to the same insertion point.
    fn matches_offsets(
        &self,
        offsets: [Option<i32>; 2],
        (start, end): Range,
        active: Option<i32>,
    ) -> bool {
        let [press, release] = offsets;
        let at = |offset: Option<i32>, edge| offset.is_some_and(|p| p == edge || p == edge - 1);
        match self.kind {
            GestureKind::MultiClick => offsets
                .into_iter()
                .all(|p| p.is_some_and(|n| (start..end).contains(&n))),
            GestureKind::Extend => {
                active.is_some_and(|edge| (edge == start || edge == end) && at(release, edge))
            }
            GestureKind::Drag => match (press, release) {
                (Some(_), Some(_)) => {
                    let forward = at(press, start) && at(release, end);
                    let backward = at(press, end) && at(release, start);
                    match active {
                        Some(edge) if edge == start => backward,
                        Some(edge) if edge == end => forward,
                        Some(_) => false,
                        None => forward || backward,
                    }
                }
                // Only the endpoint in the text can supply an offset for a
                // margin drag. A document also identifies the moving end.
                (None, Some(_)) => active.map_or_else(
                    || at(release, start) || at(release, end),
                    |edge| at(release, edge),
                ),
                (Some(_), None) => active.map_or_else(
                    || at(press, start) || at(press, end),
                    |edge| at(press, if edge == start { end } else { start }),
                ),
                _ => false,
            },
        }
    }

    // An application can put Document on an inner object while the
    // surrounding frame only supplies the role. Prefer the interface.
    fn provider(path: &[(Object, Node)]) -> Option<&Object> {
        path.iter()
            .find(|(_, node)| node.document)
            .or_else(|| {
                path.iter()
                    .find(|(_, node)| node.role.starts_with("document "))
            })
            .map(|(obj, _)| obj)
    }

    pub fn inspect(
        &self,
        bus: &impl Accessibility,
        original: Option<&Selection>,
    ) -> Option<(Selection, Option<Rect>)> {
        let (window, chromium) = bus.active(self.pid)?;
        if original.is_some_and(|s| s.window != window) {
            return None;
        }
        let scale = if chromium { self.scale } else { 1.0 };
        let press = Self::hit(bus, &window, self.local(self.point, scale))?;
        let release = if self.release == self.point {
            press.clone()
        } else {
            Self::hit(bus, &window, self.local(self.release, scale))?
        };
        let hits = [press, release];
        if original.is_some_and(|s| s.hits != hits) {
            return None;
        }
        let first = Self::path(bus, &window, hits[0].clone())?;
        let second = if hits[0] != hits[1] {
            Some(Self::path(bus, &window, hits[1].clone())?)
        } else {
            None
        };
        let last = second.as_ref().unwrap_or(&first);
        let endpoints = [(self.point, &first), (self.release, last)];
        let mut mapped = [false; 2];
        let mut container_offsets = [None; 2];
        for (i, (point, path)) in endpoints.iter().enumerate() {
            let units = if path.iter().any(|(_, n)| n.role == "document web") {
                scale
            } else {
                1.0
            };
            let (obj, node) = &path[0];
            if !contains(bus.bounds(obj)?, self.local(*point, units)) {
                return None;
            }
            // A container hit directly beside one of its descendants can
            // be a margin even when the container implements Text.
            let container =
                hits[0] != hits[1] && endpoints[1 - i].1.iter().any(|(other, _)| other == obj);
            if container && node.text {
                // Only an explicitly unmapped point can be a blank margin.
                // Keep a real offset in its own object's coordinate space.
                match bus.offset(obj, self.local(*point, units))? {
                    -1 => (),
                    offset if offset >= 0 && node.selectable() => {
                        let (start, end) = bus.range(obj)??;
                        if start < 0 || end <= start || offset < start - 1 || offset > end {
                            return None;
                        }
                        container_offsets[i] = Some(offset);
                    }
                    _ => return None,
                }
            }
            mapped[i] = node.selectable() && node.text && !container;
        }
        // A drag may start in a margin. If it spans two text leaves, require
        // one selection owner covering both to avoid copying a fragment.
        let path = match mapped {
            [true, true] => &first,
            [true, false] if first.iter().any(|(obj, _)| obj == &hits[1]) => &first,
            [false, true] if last.iter().any(|(obj, _)| obj == &hits[0]) => last,
            _ => return None,
        };
        let web = path.iter().rposition(|(_, n)| n.role == "document web");
        let margin = mapped != [true, true];
        // A local range may be just one paragraph of a larger selection.
        // Check the nearest document for every gesture and on every reread.
        let provider = Self::provider(&first);
        if provider != Self::provider(last) {
            return None;
        }
        let document = match provider {
            Some(doc) => Some((doc.clone(), bus.document_range(doc)?)),
            None => None,
        };
        if original.is_some_and(|old| old.document != document) {
            return None;
        }
        let proof = match &document {
            Some((
                _,
                DocumentRange::Selected {
                    owner,
                    range,
                    start_active,
                },
            )) => Some((owner, *range, *start_active)),
            // Unsupported is distinct from a failed or contradictory query.
            // Only a drag with two independently mapped ends can stand alone.
            Some((_, DocumentRange::Unsupported)) if margin || self.kind != GestureKind::Drag => {
                return None;
            }
            _ => None,
        };
        let mut wrappers = Vec::new();
        for (i, (obj, node)) in path.iter().enumerate().rev() {
            if !node.selectable() || !node.text {
                continue;
            }
            if mapped == [true, true] && !last.iter().any(|(other, _)| other == obj) {
                continue;
            }
            let Some(range @ (start, end)) = bus.range(obj)? else {
                continue;
            };
            if start < 0 || end <= start || end - start > 65536 {
                return None;
            }
            let child = i.checked_sub(1).map(|j| &path[j].0).filter(|child| {
                end - start == 1
                    && (margin
                        || (first.iter().any(|(o, _)| o == *child)
                            && last.iter().any(|(o, _)| o == *child)))
            });
            let mut active = None;
            let mut wrapper_required = false;
            if let Some((owner, complete, start_active)) = proof {
                if owner == obj {
                    if complete != range {
                        return None;
                    }
                    active = Some(if start_active { start } else { end });
                } else {
                    // The only allowed intervening range is a single
                    // placeholder pointing down the selected branch.
                    if child.is_none() || !path[..i].iter().any(|(o, _)| o == owner) {
                        return None;
                    }
                    wrapper_required = true;
                }
            } else if margin || self.kind == GestureKind::Extend {
                if !matches!(node.role.as_str(), "entry" | "text" | "terminal") {
                    return None;
                }
                if self.kind == GestureKind::Extend {
                    active = Some(bus.caret(obj)?)
                }
            }
            if let Some(old) = original {
                if let Some((wrapper, r)) = old.wrappers.get(wrappers.len()) {
                    if wrapper != obj || *r != range || child.is_none() {
                        return None;
                    }
                } else if old.element != *obj || old.range != range {
                    return None;
                }
            }
            let units = if web.is_some_and(|doc| i <= doc) {
                scale
            } else {
                1.0
            };
            let bounds = bus.bounds(obj)?;
            let mut offsets = [None; 2];
            for (index, (point, _)) in endpoints.iter().enumerate() {
                if !mapped[index] {
                    if *obj == hits[index] {
                        offsets[index] = container_offsets[index];
                    }
                    continue;
                }
                let at = self.local(*point, units);
                if !contains(bounds, at) {
                    return None;
                }
                let offset = bus.offset(obj, at)?;
                if offset < 0 {
                    child?;
                    wrapper_required = true;
                } else {
                    if offset < start - 1 || offset > end {
                        return None;
                    }
                    offsets[index] = Some(offset);
                }
            }
            if !self.matches_offsets(offsets, range, active) {
                child?;
                wrapper_required = true;
            }
            if wrapper_required && bus.linked_child(obj, start)? != *child? {
                return None;
            }
            let rect = bus.extents(obj, range).and_then(|r| self.global(r, units));
            if rect.is_some_and(|r| !self.near(r)) {
                return None;
            }
            // Only accept a blank margin of this text's own container.
            // A distant click in the same window is insufficient evidence.
            if margin {
                let (x, y, w, h) = rect?;
                let margin = if mapped[0] { self.release } else { self.point };
                if !contains(
                    (x.saturating_sub(32), y.saturating_sub(24), w + 64, h + 48),
                    margin,
                ) {
                    return None;
                }
            }
            let text = bus.read(obj, range)?;
            if text == "\u{fffc}" && end - start == 1 {
                let target = child?;
                if bus.linked_child(obj, start)? != *target || bus.range(obj)? != Some(range) {
                    return None;
                }
                wrappers.push((obj.clone(), range));
                continue;
            }
            if wrapper_required
                || original.is_some_and(|old| old.wrappers != wrappers)
                || text.trim().is_empty()
                || text.chars().count() != (end - start) as usize
                || text.contains('\u{fffc}')
                || original.is_some_and(|s| s.text != text)
                || bus.range(obj)? != Some(range)
            {
                return None;
            }
            if let Some((doc, expected)) = &document
                && bus.document_range(doc)? != *expected
            {
                return None;
            }
            return Some((
                Selection {
                    document,
                    window,
                    hits,
                    wrappers,
                    element: obj.clone(),
                    range,
                    text,
                },
                rect,
            ));
        }
        None
    }
}
