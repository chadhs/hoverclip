//! Uncached, window-relative AT-SPI calls on the accessibility bus.
use crate::selection::*;
use dbus::{
    blocking::{Connection, Proxy, stdintf::org_freedesktop_dbus::Properties},
    channel::Channel,
};
use std::cell::Cell;
use std::time::{Duration, Instant};

const A: &str = "org.a11y.atspi.Accessible";
const C: &str = "org.a11y.atspi.Component";
const T: &str = "org.a11y.atspi.Text";
const WINDOW: u32 = 1;
const ACTIVE: u32 = 1 << 1;
const DEFUNCT: u32 = 1 << 6;
const SHOWING: u32 = 1 << 25;
const STALE: u32 = 1 << 27;
const VISIBLE: u32 = 1 << 30;
const DOCUMENT: &str = "org.a11y.atspi.Document";
const LIMIT: Duration = Duration::from_millis(100);

pub struct Bus {
    conn: Connection,
    deadline: Cell<Instant>,
}

impl Bus {
    pub fn connect() -> Option<Self> {
        let session = Connection::new_session().ok()?;
        let (address,): (String,) = session
            .with_proxy("org.a11y.Bus", "/org/a11y/bus", LIMIT)
            .method_call("org.a11y.Bus", "GetAddress", ())
            .ok()?;
        let mut channel = Channel::open_private(&address).ok()?;
        channel.register().ok()?;
        Some(Self {
            conn: channel.into(),
            deadline: Cell::new(Instant::now()),
        })
    }

    fn remaining(&self) -> Option<Duration> {
        Some(
            self.deadline
                .get()
                .checked_duration_since(Instant::now())?
                .min(LIMIT),
        )
    }

    fn proxy<'a>(&'a self, obj: &'a Object) -> Option<Proxy<'a, &'a Connection>> {
        Some(
            self.conn
                .with_proxy(obj.0.as_str(), obj.1.clone(), self.remaining()?),
        )
    }

    fn state(&self, obj: &Object) -> Option<u32> {
        let (bits,): (Vec<u32>,) = self.proxy(obj)?.method_call(A, "GetState", ()).ok()?;
        bits.first().copied()
    }
    fn children(&self, obj: &Object) -> Option<Vec<Object>> {
        let (list,): (Vec<Object>,) = self.proxy(obj)?.method_call(A, "GetChildren", ()).ok()?;
        (list.len() <= 256).then_some(list)
    }
}

impl Accessibility for Bus {
    fn active(&self, pid: u32) -> Option<(Object, bool)> {
        // Every inspection (including after the compositor reply) gets its own budget.
        self.deadline
            .set(Instant::now() + Duration::from_millis(500));
        let desktop = (
            "org.a11y.atspi.Registry".into(),
            "/org/a11y/atspi/accessible/root".into(),
        );
        let mut result = None;
        for app in self.children(&desktop)? {
            if !app.0.starts_with(':') {
                continue;
            }
            let dbus = self.conn.with_proxy(
                "org.freedesktop.DBus",
                "/org/freedesktop/DBus",
                self.remaining()?,
            );
            let ownership: Result<(u32,), _> = dbus.method_call(
                "org.freedesktop.DBus",
                "GetConnectionUnixProcessID",
                (&app.0,),
            );
            let owner = match ownership {
                Ok((pid,)) => pid,
                // Registry membership may outlive a disconnected application.
                Err(err) if err.name() == Some("org.freedesktop.DBus.Error.NameHasNoOwner") => {
                    continue;
                }
                Err(_) => return None,
            };
            if owner != pid {
                continue;
            }
            let toolkit: String = self
                .proxy(&app)?
                .get("org.a11y.atspi.Application", "ToolkitName")
                .ok()?;
            for window in self.children(&app)? {
                if window.0 == app.0 && self.state(&window)? & ACTIVE != 0 {
                    if result.is_some() {
                        return None;
                    }
                    result = Some((window, toolkit.eq_ignore_ascii_case("chromium")));
                }
            }
        }
        result
    }
    fn child_at(&self, obj: &Object, p: Point) -> Option<Option<Object>> {
        let (child,): (Object,) = self
            .proxy(obj)?
            .method_call(C, "GetAccessibleAtPoint", (p.0, p.1, WINDOW))
            .ok()?;
        Some((child.1 != "/org/a11y/atspi/null").then_some(child))
    }
    fn parent(&self, obj: &Object) -> Option<Object> {
        self.proxy(obj)?.get(A, "Parent").ok()
    }
    fn describe(&self, obj: &Object) -> Option<Node> {
        let required = SHOWING | VISIBLE;
        if self.state(obj)? & (required | DEFUNCT | STALE | 1) != required {
            return None;
        }
        let (role,) = self.proxy(obj)?.method_call(A, "GetRoleName", ()).ok()?;
        let (attrs,) = self.proxy(obj)?.method_call(A, "GetAttributes", ()).ok()?;
        let (interfaces,): (Vec<String>,) =
            self.proxy(obj)?.method_call(A, "GetInterfaces", ()).ok()?;
        Some(Node {
            role,
            attrs,
            text: interfaces.iter().any(|s| s == T),
            document: interfaces.iter().any(|s| s == DOCUMENT),
        })
    }
    fn bounds(&self, obj: &Object) -> Option<Rect> {
        let (rect,) = self
            .proxy(obj)?
            .method_call(C, "GetExtents", (WINDOW,))
            .ok()?;
        Some(rect)
    }
    fn range(&self, obj: &Object) -> Option<Option<Range>> {
        let (n,): (i32,) = self.proxy(obj)?.method_call(T, "GetNSelections", ()).ok()?;
        match n {
            0 => Some(None),
            1 => self
                .proxy(obj)?
                .method_call(T, "GetSelection", (0i32,))
                .ok()
                .map(Some),
            _ => None,
        }
    }
    fn offset(&self, obj: &Object, p: Point) -> Option<i32> {
        let (offset,) = self
            .proxy(obj)?
            .method_call(T, "GetOffsetAtPoint", (p.0, p.1, WINDOW))
            .ok()?;
        Some(offset)
    }
    fn caret(&self, obj: &Object) -> Option<i32> {
        self.proxy(obj)?.get(T, "CaretOffset").ok()
    }
    fn document_range(&self, doc: &Object) -> Option<DocumentRange> {
        type Span = (Object, i32, Object, i32, bool);
        let result: Result<(Vec<Span>,), _> =
            self.proxy(doc)?
                .method_call(DOCUMENT, "GetTextSelections", ());
        let spans = match result {
            Ok((spans,)) => spans,
            Err(err)
                if matches!(
                    err.name(),
                    Some(
                        "org.freedesktop.DBus.Error.UnknownMethod"
                            | "org.freedesktop.DBus.Error.UnknownInterface"
                            | "org.freedesktop.DBus.Error.NotSupported"
                    )
                ) =>
            {
                return Some(DocumentRange::Unsupported);
            }
            Err(_) => return None,
        };
        let [(start, a, end, b, start_active)] = spans.as_slice() else {
            return None;
        };
        (start == end && start.0 == doc.0 && *a >= 0 && a < b).then(|| DocumentRange::Selected {
            owner: start.clone(),
            range: (*a, *b),
            start_active: *start_active,
        })
    }
    fn linked_child(&self, obj: &Object, index: i32) -> Option<Object> {
        const H: &str = "org.a11y.atspi.Hypertext";
        let (link_index,): (i32,) = self
            .proxy(obj)?
            .method_call(H, "GetLinkIndex", (index,))
            .ok()?;
        if link_index < 0 {
            return None;
        }
        let (link,): (Object,) = self
            .proxy(obj)?
            .method_call(H, "GetLink", (link_index,))
            .ok()?;
        if link.0 != obj.0 {
            return None;
        }
        let (child,) = self
            .proxy(&link)?
            .method_call("org.a11y.atspi.Hyperlink", "GetObject", (0i32,))
            .ok()?;
        Some(child)
    }
    fn read(&self, obj: &Object, r: Range) -> Option<String> {
        let (text,) = self.proxy(obj)?.method_call(T, "GetText", r).ok()?;
        Some(text)
    }
    fn extents(&self, obj: &Object, r: Range) -> Option<Rect> {
        self.proxy(obj)?
            .method_call(T, "GetRangeExtents", (r.0, r.1, WINDOW))
            .ok()
    }
}
