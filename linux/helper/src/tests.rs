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
    container_offset: i32,
    distant: bool,
    range: Option<Range>,
    offset: i32,
    other_offset: Option<i32>,
    start_active: bool,
    unsupported: bool,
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
            container_offset: -1,
            distant: false,
            range: Some((7, 11)),
            offset: 8,
            other_offset: None,
            start_active: false,
            unsupported: false,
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
            document: role.starts_with("document "),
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
        if matches!(p.0, 290 | 464) && obj == &self.object("/doc") {
            return Some(self.container_offset);
        }
        if self.unmapped && obj == &self.object("/doc") {
            return Some(-1);
        }
        if self.wrapper.is_some() && obj == &self.object("/doc") {
            return Some(8);
        }
        if (p.0 > 512 || p.1 > 420) && self.other_offset.is_some() {
            return self.other_offset;
        }
        self.mapped.set(p);
        Some(self.offset)
    }
    fn caret(&self, _: &Object) -> Option<i32> {
        let (start, end) = self.range?;
        Some(if self.start_active { start } else { end })
    }
    fn document_range(&self, _: &Object) -> Option<DocumentRange> {
        if self.unsupported {
            return Some(DocumentRange::Unsupported);
        }

        if self.split {
            return None;
        }
        Some(DocumentRange::Selected {
            owner: self.object(if self.ancestor_range {
                "/doc"
            } else {
                self.leaf
            }),
            range: self.range?,
            start_active: self.start_active,
        })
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
        kind: GestureKind::MultiClick,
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
        offset: 7,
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
    g.kind = GestureKind::Drag;
    let split = Tree::default();
    assert!(g.inspect(&split, None).is_none());
    assert_eq!(split.reads.get(), 0);
    let doc = Tree {
        ancestor_range: true,
        offset: 7,
        other_offset: Some(11),
        ..Tree::default()
    };
    assert!(g.inspect(&doc, None).is_some());
    std::mem::swap(&mut g.point, &mut g.release);
    assert!(g.inspect(&doc, None).is_none());
    let reversed = Tree {
        start_active: true,
        ..doc
    };
    assert!(g.inspect(&reversed, None).is_some());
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
    g.kind = GestureKind::Drag;
    let tree = Tree {
        container: "panel",
        role: "text",
        offset: 10,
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
        linked: true,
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
    g.kind = GestureKind::Drag;
    for no_container_text in [false, true] {
        let tree = Tree {
            offset: 10,
            no_container_text,
            ..Tree::default()
        };
        assert!(g.inspect(&tree, None).is_some());
    }
}

#[test]
fn extension_and_margin_require_complete_document_selection() {
    let mut g = gesture();
    g.kind = GestureKind::Extend;
    let complete = Tree {
        role: "paragraph",
        offset: 10,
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
    g.kind = GestureKind::Drag;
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

#[test]
fn document_split_rejects_multiclick_and_revalidation() {
    let g = gesture();
    let (selection, _) = g.inspect(&Tree::default(), None).unwrap();
    let split = Tree {
        split: true,
        ..Tree::default()
    };
    assert!(g.inspect(&split, None).is_none());
    assert!(copy(&g, &split, &selection, || true).is_none());
    assert_eq!(split.reads.get(), 0);
}

#[test]
fn mapped_wrapper_also_requires_a_verified_link_target() {
    let tree = Tree {
        wrapper: Some("\u{fffc}"),
        linked: false,
        ..Tree::default()
    };
    assert!(gesture().inspect(&tree, None).is_none());
    assert_eq!(tree.reads.get(), 0);
}

#[test]
fn shift_click_in_the_interior_cannot_reuse_an_old_selection() {
    let mut g = gesture();
    g.kind = GestureKind::Extend;
    let tree = Tree {
        offset: 9,
        ..Tree::default()
    };
    assert!(g.inspect(&tree, None).is_none());
    assert_eq!(tree.reads.get(), 0);
}

#[test]
fn drag_must_reach_both_carets_in_either_direction() {
    let mut g = gesture();
    g.release.0 += 5;
    g.kind = GestureKind::Drag;
    for (a, b, valid) in [
        (6, 10, true),
        (7, 11, true),
        (7, 8, false),
        (8, 9, false),
        (8, 11, false),
    ] {
        for (offset, second) in [(a, b), (b, a)] {
            let tree = Tree {
                offset,
                other_offset: Some(second),
                start_active: second < offset,
                ..Tree::default()
            };
            assert_eq!(g.inspect(&tree, None).is_some(), valid);
            assert_eq!(tree.reads.get(), usize::from(valid));
        }
    }
}

#[test]
fn extension_follows_moving_end_in_document_or_standalone_entry() {
    let mut g = gesture();
    g.kind = GestureKind::Extend;
    for container in ["document web", "panel"] {
        for start_active in [true, false] {
            for offset in [6, 7, 8, 9, 10, 11] {
                let tree = Tree {
                    role: "entry",
                    container,
                    start_active,
                    offset,
                    ..Tree::default()
                };
                let valid = if start_active {
                    offset <= 7
                } else {
                    offset >= 10
                };
                assert_eq!(g.inspect(&tree, None).is_some(), valid);
                assert_eq!(tree.reads.get(), usize::from(valid));
            }
        }
    }
}

#[test]
fn require_link_target_even_when_offsets_match_on_reread() {
    let g = gesture();
    let tree = Tree {
        wrapper: Some("\u{fffc}"),
        linked: true,
        ..Tree::default()
    };
    let (original, _) = g.inspect(&tree, None).unwrap();
    let changed = Tree {
        wrapper: Some("\u{fffc}"),
        linked: false,
        ..Tree::default()
    };
    assert!(copy(&g, &changed, &original, || true).is_none());
    assert_eq!(changed.reads.get(), 0);
}

#[test]
fn unsupported_document_api_only_allows_verified_two_ended_drag() {
    let tree = Tree {
        unsupported: true,
        offset: 7,
        other_offset: Some(10),
        ..Tree::default()
    };
    let mut g = gesture();
    assert!(g.inspect(&tree, None).is_none());
    g.kind = GestureKind::Extend;
    assert!(g.inspect(&tree, None).is_none());
    g.kind = GestureKind::Drag;
    g.release.0 += 10;
    assert!(g.inspect(&tree, None).is_some());
}

#[test]
fn margin_can_land_on_a_wrapper_or_the_range_owner() {
    for ancestor_range in [false, true] {
        for start_active in [true, false] {
            let mut g = gesture();
            g.kind = GestureKind::Drag;
            g.point.0 -= 30;
            if start_active {
                std::mem::swap(&mut g.point, &mut g.release)
            }
            let tree = Tree {
                ancestor_range,
                start_active,
                offset: 10,
                linked: true,
                wrapper: (!ancestor_range).then_some("\u{fffc}"),
                ..Tree::default()
            };
            assert!(g.inspect(&tree, None).is_some());
        }
    }
}

#[test]
fn multiclick_requires_a_selected_character() {
    for offset in [6, 7, 10, 11] {
        let tree = Tree {
            offset,
            ..Tree::default()
        };
        let expected = (7..11).contains(&offset);
        assert_eq!(gesture().inspect(&tree, None).is_some(), expected);
        assert_eq!(tree.reads.get(), usize::from(expected));
    }
}

#[test]
fn drag_cannot_end_on_the_documents_anchor() {
    let mut g = gesture();
    g.kind = GestureKind::Drag;
    g.release.0 += 5;
    let tree = Tree {
        offset: 10,
        other_offset: Some(7),
        start_active: false,
        ..Tree::default()
    };
    assert!(g.inspect(&tree, None).is_none());
    assert_eq!(tree.reads.get(), 0);
}

#[test]
fn hidden_text_attribute_rejected_before_read() {
    let tree = Tree {
        attr: Some(("display", "HIDDEN_TEXT")),
        ..Tree::default()
    };
    assert!(gesture().inspect(&tree, None).is_none());
    assert_eq!(tree.reads.get(), 0);
}

#[test]
fn a_mapped_container_must_agree_with_both_selection_edges() {
    let mut g = gesture();
    g.point.0 -= 30;
    g.kind = GestureKind::Drag;
    for container_offset in [-1, 1, 6, 7, 8, 10] {
        let tree = Tree {
            ancestor_range: true,
            offset: 10,
            container_offset,
            ..Tree::default()
        };
        let valid = matches!(container_offset, -1 | 6 | 7);
        assert_eq!(g.inspect(&tree, None).is_some(), valid);
        assert_eq!(tree.reads.get(), usize::from(valid));
    }
}
