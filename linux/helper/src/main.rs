mod bus;
mod clipboard;
mod selection;

use selection::{Accessibility, Gesture, GestureKind, Selection};
use std::{
    io::{self, BufRead},
    sync::mpsc::{self, RecvTimeoutError},
    time::{Duration, Instant},
};

fn gesture() -> Option<Gesture> {
    let mut args = std::env::args().skip(1);
    let pid = args.next()?.parse().ok()?;
    let scale: f64 = args.next()?.parse().ok()?;
    let kind = match args.next()?.as_str() {
        "click" => GestureKind::MultiClick,
        "drag" => GestureKind::Drag,
        "extend" => GestureKind::Extend,
        _ => return None,
    };
    let mut coord = || args.next()?.parse::<i32>().ok();
    let origin = (coord()?, coord()?);
    let point = (coord()?, coord()?);
    let release = (coord()?, coord()?);
    (pid > 0 && (0.25..=8.0).contains(&scale) && args.next().is_none()).then_some(Gesture {
        pid,
        kind,
        scale,
        origin,
        point,
        release,
    })
}

// No clipboard operation until the click, a fresh inspection and a final
// acknowledgement from the compositor via this request's private pipe.
fn copy(
    g: &Gesture,
    bus: &impl Accessibility,
    original: &Selection,
    confirm: impl FnOnce() -> bool,
) -> Option<String> {
    g.inspect(bus, Some(original))?;
    if !confirm() {
        return None;
    }
    // The compositor acknowledgement is asynchronous. Recheck after the wait.
    let (current, _) = g.inspect(bus, Some(original))?;
    Some(current.text)
}

fn run(g: Gesture) -> Option<()> {
    let bus = bus::Bus::connect()?;
    let (original, rect) = g.inspect(&bus, None)?;
    let (x, y, w, h) = rect.unwrap_or_default();
    println!("eligible {x} {y} {w} {h}");
    let (tx, rx) = mpsc::sync_channel(2);
    std::thread::spawn(move || {
        for line in io::stdin().lock().lines().take(3) {
            let Ok(cmd) = line else { break };
            if tx.send(cmd).is_err() {
                break;
            }
        }
    });
    let expiry = Instant::now() + Duration::from_secs(6);
    while Instant::now() < expiry {
        match rx.recv_timeout(Duration::from_millis(300)) {
            Ok(cmd) if cmd == "copy" => {
                let clipboard = clipboard::Clipboard::prepare()?;
                let text = copy(&g, &bus, &original, || {
                    println!("validated");
                    rx.recv_timeout(Duration::from_millis(250)).as_deref() == Ok("commit")
                })?;
                drop(bus);
                drop(original);
                // End the cancellable request before taking ownership. A
                // delayed Wayland round trip must not kill the new owner.
                println!("prepared");
                if rx.recv_timeout(Duration::from_millis(100)).as_deref() != Ok("publish") {
                    return None;
                }
                return clipboard.serve(text);
            }
            Err(RecvTimeoutError::Timeout) => {
                g.inspect(&bus, Some(&original))?;
            }
            _ => return None,
        }
    }
    None
}

fn main() {
    // Do not put application-provided data into shell diagnostics.
    std::panic::set_hook(Box::new(|_| {}));
    if gesture().and_then(run).is_none() {
        println!("dismiss");
        std::process::exit(1)
    }
}

#[cfg(test)]
mod tests;
