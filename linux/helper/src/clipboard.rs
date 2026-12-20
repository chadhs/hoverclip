//! One regular selection source. Never request the contents of an offer.
use std::{
    fs::File,
    io::Write,
    sync::{Arc, mpsc},
    time::Duration,
};
use wayland_client::{
    Connection, Dispatch, EventQueue, QueueHandle, delegate_noop, event_created_child,
    globals::{GlobalListContents, registry_queue_init},
    protocol::{wl_registry, wl_seat::WlSeat},
};
use wayland_protocols::ext::data_control::v1::client::{
    ext_data_control_device_v1::{self as device, ExtDataControlDeviceV1 as Device},
    ext_data_control_manager_v1::ExtDataControlManagerV1 as Manager,
    ext_data_control_offer_v1::ExtDataControlOfferV1 as Offer,
    ext_data_control_source_v1::{self as source, ExtDataControlSourceV1 as Source},
};

const TYPES: [&str; 3] = ["text/plain;charset=utf-8", "text/plain", "UTF8_STRING"];

pub struct Clipboard {
    queue: EventQueue<Owner>,
    device: Device,
    source: Source,
}

struct Owner {
    bytes: Arc<str>,
    done: bool,
    transfers: mpsc::Sender<()>,
}

impl Clipboard {
    pub fn prepare() -> Option<Self> {
        let conn = Connection::connect_to_env().ok()?;
        let (globals, queue) = registry_queue_init(&conn).ok()?;
        let q = queue.handle();
        let seat: WlSeat = globals.bind(&q, 1..=1, ()).ok()?;
        let manager: Manager = globals.bind(&q, 1..=1, ()).ok()?;
        let device = manager.get_data_device(&seat, &q, ());
        let source = manager.create_data_source(&q, ());
        for mime in TYPES {
            source.offer(mime.into())
        }
        Some(Self {
            queue,
            device,
            source,
        })
    }

    pub fn serve(mut self, text: String) -> Option<()> {
        let (transfers, drained) = mpsc::channel();
        let mut owner = Owner {
            transfers,
            bytes: text.into(),
            done: false,
        };
        let result = self.dispatch(&mut owner);
        // Cancelled prohibits new sends, but a paste already handed a pipe
        // must be allowed to finish. A stuck recipient cannot delay teardown.
        drop(owner);
        let _ = drained.recv_timeout(Duration::from_millis(200));
        result
    }

    fn dispatch(&mut self, owner: &mut Owner) -> Option<()> {
        self.device.set_selection(Some(&self.source));
        self.queue.roundtrip(owner).ok()?;
        if owner.done {
            return None;
        }
        println!("copied");
        while !owner.done {
            self.queue.blocking_dispatch(owner).ok()?;
        }
        Some(())
    }
}

impl Dispatch<Source, ()> for Owner {
    fn event(
        state: &mut Self,
        _: &Source,
        event: source::Event,
        _: &(),
        _: &Connection,
        _: &QueueHandle<Self>,
    ) {
        match event {
            source::Event::Cancelled => state.done = true,
            source::Event::Send { mime_type, fd }
                if TYPES.contains(&mime_type.as_str()) && Arc::strong_count(&state.bytes) <= 8 =>
            {
                // A paste target that stops reading must not block cancellation.
                let bytes = state.bytes.clone();
                let transfer = state.transfers.clone();
                std::thread::spawn(move || {
                    let _guard = transfer;
                    let _ = File::from(fd).write_all(bytes.as_bytes());
                });
            }
            _ => (),
        }
    }
}

impl Dispatch<Device, ()> for Owner {
    event_created_child!(Owner, Device, [device::EVT_DATA_OFFER_OPCODE => (Offer, ())]);
    fn event(
        state: &mut Self,
        _: &Device,
        event: device::Event,
        _: &(),
        _: &Connection,
        _: &QueueHandle<Self>,
    ) {
        match event {
            device::Event::Finished => state.done = true,
            device::Event::DataOffer { id } => id.destroy(),
            _ => (),
        }
    }
}

impl Dispatch<wl_registry::WlRegistry, GlobalListContents> for Owner {
    fn event(
        _: &mut Self,
        _: &wl_registry::WlRegistry,
        _: wl_registry::Event,
        _: &GlobalListContents,
        _: &Connection,
        _: &QueueHandle<Self>,
    ) {
    }
}
delegate_noop!(Owner: ignore Manager);
delegate_noop!(Owner: ignore WlSeat);
delegate_noop!(Owner: ignore Offer);
