use super::{copy, selection::*};
use std::cell::Cell;

struct Tree {
    app: &'static str,
    window: &'static str,
    leaf: &'static str,
    role: &'static str,
    sibling_role: &'static str,
    container: &'static str,
    attr: Option<(&'static str, &'static str)>,
    chromium: bool,
    ancestor_range: bool,
    wrapper: Option<&'static str>,
    unmapped: bool,
    linked: bool,
    split: bool,
    no_container_text: bool,
    distant: bool,
    range: Option<Range>,
    offset: i32,
    text: &'static str,
    reads: Cell<usize>,
    moved: Cell<bool>,
    hit: Cell<Point>,
    mapped: Cell<Point>,
}
impl Default for Tree {
    fn default() -> Self {
        Self {
            app: ":1.20",
            window: "/window",
            leaf: "/leaf",
            role: "static",
            sibling_role: "static",
            container: "document web",
            attr: None,
            chromium: true,
            ancestor_range: false,
            wrapper: None,
            unmapped: false,
            linked: false,
            split: false,
            no_container_text: false,
            distant: false,
            range: Some((7, 11)),
            offset: 8,
            text: "café",
            reads: Cell::default(),
            moved: Cell::default(),
            hit: Cell::default(),
            mapped: Cell::default(),
        }
    }
}

impl Tree {
    fn object(&self, path: &'static str) -> Object {
        (self.app.into(), path.into())
    }
}

impl Accessibility for Tree {
    fn active(&self, pid: u32) -> Option<(Object, bool)> {
        (pid == 123).then(|| (self.object(self.window), self.chromium))
    }
    fn child_at(&self, obj: &Object, p: Point) -> Option<Option<Object>> {
        self.hit.set(p);
        Some((obj == &self.object(self.window)).then(|| {
            self.object(if p.1 > 420 {
                "/sibling"
            } else if p.0 == 464 {
                "/doc"
            } else {
                self.leaf
            })
        }))
    }
    fn parent(&self, obj: &Object) -> Option<Object> {
        Some(self.object(
            if obj == &self.object(self.leaf) || obj == &self.object("/sibling") {
                "/doc"
            } else {
                self.window
            },
        ))
    }
    fn describe(&self, obj: &Object) -> Option<Node> {
        let leaf = obj == &self.object(self.leaf) || obj == &self.object("/sibling");
        let role = if obj == &self.object("/sibling") {
            self.sibling_role
        } else if leaf {
            self.role
        } else if obj == &self.object("/doc") {
            self.container
        } else {
            "frame"
        };
        if role == "missing" {
            return None;
        }
        let mut node = Node {
            role: role.into(),
            attrs: Default::default(),
            text: role != "frame" && (leaf || !self.no_container_text),
        };
        if leaf && let Some((k, v)) = self.attr {
            node.attrs.insert(k.into(), v.into());
        }
        Some(node)
    }
    fn bounds(&self, _: &Object) -> Option<Rect> {
        Some(if self.chromium && self.container == "document web" {
            (460, 350, 140, 150)
        } else {
            (290, 220, 90, 50)
        })
    }
    fn range(&self, obj: &Object) -> Option<Option<Range>> {
        if let Some(wrapper) = self.wrapper
            && obj == &self.object("/doc")
        {
            return Some(Some((8, 8 + wrapper.chars().count() as i32)));
        }
        if (obj == &self.object("/doc")) == self.ancestor_range {
            Some(if self.moved.get() {
                Some((8, 12))
            } else {
                self.range
            })
        } else {
            Some(None)
        }
    }
    fn offset(&self, obj: &Object, p: Point) -> Option<i32> {
        if self.unmapped && obj == &self.object("/doc") {
            return Some(-1);
        }
        self.mapped.set(p);
        Some(self.offset)
    }
    fn document_range(&self, _: &Object) -> Option<(Object, Range)> {
        if self.split {
            return None;
        }
        Some((self.object(self.leaf), self.range?))
    }
    fn linked_child(&self, _: &Object, _: i32) -> Option<Object> {
        self.linked.then(|| self.object(self.leaf))
    }
    fn read(&self, obj: &Object, _: Range) -> Option<String> {
        if let Some(wrapper) = self.wrapper
            && obj == &self.object("/doc")
        {
            return Some(wrapper.into());
        }
        self.reads.set(self.reads.get() + 1);
        Some(self.text.into())
    }
    fn extents(&self, _: &Object, _: Range) -> Option<Rect> {
        if self.distant {
            return Some((5, 5, 20, 20));
        }
        Some(if self.chromium && self.container == "document web" {
            (480, 368, 96, 32)
        } else {
            (300, 230, 60, 20)
        })
    }
}

fn gesture() -> Gesture {
    Gesture {
        pid: 123,
        extending: false,
        origin: (-2400, 38),
        point: (-2080, 278),
        release: (-2080, 278),
        scale: 1.6,
    }
}

#[test]
fn rejects_before_reading() {
    for tree in [
        Tree {
            role: "password text",
            ..Tree::default()
        },
        Tree {
            role: "unknown",
            ..Tree::default()
        },
        Tree {
            container: "protected",
            ..Tree::default()
        },
        Tree {
            container: "missing",
            ..Tree::default()
        },
        Tree {
            role: "canvas",
            ancestor_range: true,
            ..Tree::default()
        },
        Tree {
            attr: Some(("input-type", "PASSWORD")),
            ..Tree::default()
        },
        Tree {
            attr: Some(("input-type", "unknown")),
            ..Tree::default()
        },
        Tree {
            attr: Some(("protected", "true")),
            ..Tree::default()
        },
        Tree {
            attr: Some(("-webkit-text-security", "disc")),
            ..Tree::default()
        },
        Tree {
            range: None,
            ..Tree::default()
        },
        Tree {
            range: Some((-1, 5)),
            ..Tree::default()
        },
        Tree {
            range: Some((1, 1)),
            ..Tree::default()
        },
        Tree {
            range: Some((0, 65537)),
            ..Tree::default()
        },
        Tree {
            offset: -1,
            ..Tree::default()
        },
        Tree {
            offset: 5,
            ..Tree::default()
        },
        Tree {
            offset: 12,
            ..Tree::default()
        },
    ] {
        assert!(gesture().inspect(&tree, None).is_none());
        assert_eq!(tree.reads.get(), 0);
    }
}

#[test]
fn rejects_empty_partial_and_object_text() {
    for text in ["", "    ", "abc", "ab\u{fffc}c"] {
        assert!(
            gesture()
                .inspect(
                    &Tree {
                        text,
                        ..Tree::default()
                    },
                    None
                )
                .is_none()
        );
    }
}

#[test]
fn chromium_document_ancestor_uses_physical_pixels() {
    let tree = Tree {
        ancestor_range: true,
        offset: 6,
        ..Tree::default()
    };
    let (_, bounds) = gesture().inspect(&tree, None).unwrap();
    assert_eq!(tree.hit.get(), (512, 384));
    assert_eq!(tree.mapped.get(), (512, 384));
    assert_eq!(bounds, Some((-2100, 268, 60, 20)));
}

#[test]
fn browser_controls_and_native_toolkits_use_logical_offsets() {
    for tree in [
        Tree {
            container: "panel",
            role: "entry",
            ..Tree::default()
        },
        Tree {
            chromium: false,
            ..Tree::default()
        },
    ] {
        gesture().inspect(&tree, None).unwrap();
        assert_eq!(
            tree.hit.get(),
            if tree.chromium {
                (512, 384)
            } else {
                (320, 240)
            }
        );
        assert_eq!(tree.mapped.get(), (320, 240));
    }
}

#[test]
fn stale_copy_never_reaches_clipboard() {
    let g = gesture();
    let (original, _) = g.inspect(&Tree::default(), None).unwrap();
    for changed in [
        Tree {
            app: ":1.21",
            ..Tree::default()
        },
        Tree {
            window: "/other",
            ..Tree::default()
        },
        Tree {
            leaf: "/replacement",
            ..Tree::default()
        },
        Tree {
            range: Some((8, 12)),
            ..Tree::default()
        },
        Tree {
            text: "cafe",
            ..Tree::default()
        },
        Tree {
            role: "password text",
            ..Tree::default()
        },
        Tree {
            range: None,
            ..Tree::default()
        },
    ] {
        assert!(copy(&g, &changed, &original, || panic!()).is_none());
        if changed.role == "password text" {
            assert_eq!(changed.reads.get(), 0)
        }
    }
}

#[test]
fn only_a_confirmed_copy_writes_exact_bytes() {
    let g = gesture();
    let tree = Tree {
        text: " é\n ",
        ..Tree::default()
    };
    let (original, _) = g.inspect(&tree, None).unwrap();
    let mut clipboard = Vec::new();
    for accepted in [false, true] {
        let result = copy(&g, &tree, &original, || accepted).map(|text| clipboard.push(text));
        assert_eq!(result.is_some(), accepted);
    }
    assert_eq!(clipboard, [" é\n "]);
}

#[test]
fn cancellation_during_compositor_round_trip_rechecks_selection() {
    let g = gesture();
    let tree = Tree::default();
    let (original, _) = g.inspect(&tree, None).unwrap();
    // Move the range between the initial validation and compositor reply.
    assert!(
        copy(&g, &tree, &original, || {
            tree.moved.set(true);
            true
        },)
        .is_none()
    );
}

#[test]
fn distant_short_range_rejected_before_text() {
    let tree = Tree {
        distant: true,
        ..Tree::default()
    };
    assert!(gesture().inspect(&tree, None).is_none());
    assert_eq!(tree.reads.get(), 0);
}

#[test]
fn reject_paragraph_fragments_but_allow_a_shared_document_range() {
    let mut g = gesture();
    g.release.1 += 30;
    let split = Tree::default();
    assert!(g.inspect(&split, None).is_none());
    assert_eq!(split.reads.get(), 0);
    let doc = Tree {
        ancestor_range: true,
        ..Tree::default()
    };
    assert!(g.inspect(&doc, None).is_some());
    std::mem::swap(&mut g.point, &mut g.release);
    assert!(g.inspect(&doc, None).is_some());
}

#[test]
fn release_field_must_also_be_safe() {
    let mut g = gesture();
    g.release.1 += 30;
    let tree = Tree {
        ancestor_range: true,
        sibling_role: "password text",
        ..Tree::default()
    };
    assert!(g.inspect(&tree, None).is_none());
    assert_eq!(tree.reads.get(), 0);
}

#[test]
fn unrelated_panel_cannot_supply_the_other_endpoint() {
    let mut g = gesture();
    g.release.1 += 90;
    let tree = Tree {
        sibling_role: "panel",
        ..Tree::default()
    };
    assert!(g.inspect(&tree, None).is_none());
    assert_eq!(tree.reads.get(), 0);
}

#[test]
fn allow_a_nearby_margin_in_the_same_container_in_either_direction() {
    let mut g = gesture();
    g.point.0 -= 30;
    let tree = Tree {
        container: "panel",
        role: "text",
        ..Tree::default()
    };
    assert!(g.inspect(&tree, None).is_some());
    std::mem::swap(&mut g.point, &mut g.release);
    assert!(g.inspect(&tree, None).is_some());
}

#[test]
fn browser_single_placeholder_can_resolve_to_a_selected_child() {
    let tree = Tree {
        wrapper: Some("\u{fffc}"),
        ..Tree::default()
    };
    let g = gesture();
    let (selection, _) = g.inspect(&tree, None).unwrap();
    assert_eq!(selection.text, "café");
    assert!(copy(&g, &tree, &selection, || true).is_some());
    let mixed = Tree {
        wrapper: Some("a\u{fffc}"),
        ..Tree::default()
    };
    assert!(g.inspect(&mixed, None).is_none());
    assert_eq!(mixed.reads.get(), 0);
}

#[test]
fn nearby_document_margin_can_use_the_selected_child() {
    let mut g = gesture();
    g.point.0 -= 30;
    for no_container_text in [false, true] {
        let tree = Tree {
            no_container_text,
            ..Tree::default()
        };
        assert!(g.inspect(&tree, None).is_some());
    }
}

#[test]
fn extension_and_margin_require_complete_document_selection() {
    let mut g = gesture();
    g.extending = true;
    let complete = Tree {
        role: "paragraph",
        ..Tree::default()
    };
    let (selection, _) = g.inspect(&complete, None).unwrap();
    let split = Tree {
        split: true,
        role: "paragraph",
        ..Tree::default()
    };
    assert!(g.inspect(&split, None).is_none());
    assert!(copy(&g, &split, &selection, || true).is_none());
    g.extending = false;
    g.point.0 -= 30;
    assert!(g.inspect(&split, None).is_none());
    assert_eq!(split.reads.get(), 0);
}

#[test]
fn unmapped_placeholder_needs_a_matching_hyperlink() {
    for linked in [false, true] {
        let tree = Tree {
            wrapper: Some("\u{fffc}"),
            unmapped: true,
            linked,
            ..Tree::default()
        };
        assert_eq!(gesture().inspect(&tree, None).is_some(), linked);
        assert_eq!(tree.reads.get(), usize::from(linked));
    }
}
