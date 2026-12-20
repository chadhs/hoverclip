"""Run the production executable against a private, synthetic AT-SPI tree."""
import os
import subprocess
import threading

import dbus
import dbus.service
from dbus.mainloop.glib import DBusGMainLoop
from gi.repository import GLib
from wayland import test_copy

A = "org.a11y.atspi.Accessible"
C = "org.a11y.atspi.Component"
T = "org.a11y.atspi.Text"
ROOT = "/org/a11y/atspi/accessible/root"


class Fixture(dbus.service.Object):
    # All objects belong to this unique bus owner. No live registry is used.
    role = "text"
    reads = 0
    document = False
    split = False
    offset = 6
    wrapper = False
    linked = False
    link_queries = 0
    multiple = False
    selections = 1
    state = (1 << 30) | (1 << 25) | 2
    provider = "/doc"
    margin = False
    last_offset = None

    @dbus.service.method("org.a11y.Bus", out_signature="s")
    def GetAddress(self):
        return address

    @dbus.service.method(A, out_signature="a(so)", path_keyword="path")
    def GetChildren(self, path):
        if path == ROOT:
            return [(":1.999999", "/dead"), (name, "/app")]
        return [(name, "/window"), (name, "/other")] if Fixture.multiple else [(name, "/window")]

    @dbus.service.method("org.freedesktop.DBus.Properties", in_signature="ss", out_signature="v", path_keyword="path")
    def Get(self, interface, key, path):
        if key == "ToolkitName":
            return "chromium"
        assert key == "Parent"
        parent = "/doc" if path == "/entry" and Fixture.document else "/window"
        return dbus.Struct((name, dbus.ObjectPath(parent)), signature="so")

    @dbus.service.method("org.a11y.atspi.Document", out_signature="a((so)i(so)ib)", path_keyword="path")
    def GetTextSelections(self, path):
        if path != Fixture.provider:
            raise dbus.exceptions.DBusException("unsupported", name="org.freedesktop.DBus.Error.UnknownMethod")
        anchor = "/sibling" if Fixture.split else "/entry"
        return [((name, anchor), 5, (name, "/entry"), 11, False)]

    @dbus.service.method("org.a11y.atspi.Hypertext", in_signature="i", out_signature="i")
    def GetLinkIndex(self, index):
        Fixture.link_queries += 1
        return 0

    @dbus.service.method("org.a11y.atspi.Hypertext", in_signature="i", out_signature="(so)")
    def GetLink(self, index):
        return name, "/doc"

    @dbus.service.method("org.a11y.atspi.Hyperlink", in_signature="i", out_signature="(so)")
    def GetObject(self, index):
        return name, "/entry" if Fixture.linked else "/sibling"

    @dbus.service.method(A, out_signature="au")
    def GetState(self):
        return [Fixture.state, 0]

    @dbus.service.method(A, out_signature="s", path_keyword="path")
    def GetRoleName(self, path):
        if path == "/doc":
            return "document text"
        return "frame" if path == "/window" else Fixture.role

    @dbus.service.method(A, out_signature="a{ss}")
    def GetAttributes(self):
        return {}

    @dbus.service.method(A, out_signature="as", path_keyword="path")
    def GetInterfaces(self, path):
        interfaces = [A, C, T]
        if Fixture.document and path == Fixture.provider:
            interfaces.append("org.a11y.atspi.Document")
        return interfaces

    @dbus.service.method(C, in_signature="iiu", out_signature="(so)")
    def GetAccessibleAtPoint(self, x, y, coords):
        assert x in (512, 520) and (y, coords) == (384, 1)
        return name, "/doc" if Fixture.margin and x == 512 else "/entry"

    @dbus.service.method(C, in_signature="u", out_signature="(iiii)")
    def GetExtents(self, coords):
        return 290, 220, 100, 50

    @dbus.service.method(T, out_signature="i", path_keyword="path")
    def GetNSelections(self, path):
        if path == "/doc":
            return int(Fixture.wrapper)
        return Fixture.selections

    @dbus.service.method(T, in_signature="i", out_signature="ii", path_keyword="path")
    def GetSelection(self, index, path):
        if path == "/doc":
            return 7, 8
        return 5, 11

    @dbus.service.method(T, in_signature="iiu", out_signature="i")
    def GetOffsetAtPoint(self, x, y, coords):
        assert x in (320, 325) and (y, coords) == (240, 1)
        if x == 325 and Fixture.last_offset is not None:
            return Fixture.last_offset
        return Fixture.offset + int(x == 325)

    @dbus.service.method(T, in_signature="ii", out_signature="s", path_keyword="path")
    def GetText(self, start, end, path):
        if path == "/doc":
            return "\ufffc"
        assert (start, end) == (5, 11)
        Fixture.reads += 1
        return "sample"

    @dbus.service.method(T, in_signature="iiu", out_signature="iiii")
    def GetRangeExtents(self, start, end, coords):
        return 300, 230, 64, 20


DBusGMainLoop(set_as_default=True)
with subprocess.Popen(["dbus-daemon", "--session", "--nofork", "--print-address"],
                      stdout=subprocess.PIPE, text=True) as daemon:
    try:
        address = daemon.stdout.readline().strip()
        assert address
        bus = dbus.bus.BusConnection(address)
        name = bus.get_unique_name()
        bus.request_name("org.a11y.Bus")
        bus.request_name("org.a11y.atspi.Registry")
        objects = [Fixture(bus, p) for p in ("/org/a11y/bus", ROOT, "/app", "/window", "/other", "/entry", "/doc")]
        loop = GLib.MainLoop()
        threading.Thread(target=loop.run, daemon=True).start()
        command = ["helper/target/release/hoverpop-helper", str(os.getpid()), "1.6", "click",
                   "-2400", "38", "-2080", "278", "-2080", "278"]
        env = {"DBUS_SESSION_BUS_ADDRESS": address}
        with subprocess.Popen(command, env=env, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                              stderr=subprocess.PIPE, text=True) as child:
            assert child.stdout.readline() == "eligible -2100 268 64 20\n"
            # Simulate a role change with the popup still open.
            Fixture.role = "password text"
            assert child.wait(timeout=2) == 1
            assert child.stdout.read() == "dismiss\n"
            assert not child.stderr.read()
        result = subprocess.run(command, env=env, input="", capture_output=True, text=True, timeout=2)
        assert result.returncode == 1 and result.stdout == "dismiss\n" and not result.stderr
        assert Fixture.reads == 1
        Fixture.role = "text"
        for prop, bad in [("multiple", True), ("selections", 2), ("state", 2), ("state", (1 << 25) | 2),
                          ("offset", 4), ("offset", 11),
                          ("state", Fixture.state | (1 << 6)), ("state", Fixture.state | (1 << 27))]:
            old = getattr(Fixture, prop)
            setattr(Fixture, prop, bad)
            result = subprocess.run(command, env=env, input="", capture_output=True, text=True, timeout=2)
            assert result.returncode == 1 and result.stdout == "dismiss\n" and Fixture.reads == 1
            setattr(Fixture, prop, old)
        wrong_pid = [command[0], str(os.getpid()+1), *command[2:]]
        result = subprocess.run(wrong_pid, env=env, input="", capture_output=True, text=True, timeout=2)
        assert result.returncode == 1 and result.stdout == "dismiss\n" and Fixture.reads == 1
        extension = command.copy()
        extension[3] = "extend"
        Fixture.document = True
        Fixture.role = "paragraph"
        Fixture.split = True
        result = subprocess.run(extension, env=env, input="", capture_output=True, text=True, timeout=2)
        assert result.stdout == "dismiss\n" and Fixture.reads == 1
        result = subprocess.run(command, env=env, input="", capture_output=True, text=True, timeout=2)
        assert result.stdout == "dismiss\n" and Fixture.reads == 1
        Fixture.split = False
        result = subprocess.run(extension, env=env, input="", capture_output=True, text=True, timeout=2)
        assert result.stdout == "dismiss\n" and Fixture.reads == 1
        drag = command.copy()
        drag[3], drag[-2] = "drag", "-2075"
        Fixture.offset = 7
        result = subprocess.run(drag, env=env, input="", capture_output=True, text=True, timeout=2)
        assert result.stdout == "dismiss\n" and Fixture.reads == 1
        # A directly hit container with an offset outside the range is
        # contradictory evidence, even near the selected child's bounds.
        Fixture.last_offset = 10
        Fixture.offset = 1
        Fixture.margin = True
        result = subprocess.run(drag, env=env, input="", capture_output=True, text=True, timeout=2)
        assert result.stdout == "dismiss\n" and Fixture.reads == 1
        Fixture.margin = False
        # The selection provider can be a child of the document-role frame.
        Fixture.provider = "/entry"
        Fixture.offset = 5
        Fixture.split = True
        result = subprocess.run(drag, env=env, input="", capture_output=True, text=True, timeout=2)
        assert result.stdout == "dismiss\n" and Fixture.reads == 1
        Fixture.split = False
        test_copy(drag, env)
        Fixture.provider = "/doc"
        Fixture.wrapper = True
        reads = Fixture.reads
        for offset in (6, 7, 8):
            Fixture.offset = offset
            result = subprocess.run(command, env=env, input="", capture_output=True, text=True, timeout=2)
            assert result.stdout == "dismiss\n" and Fixture.reads == reads
        assert Fixture.link_queries == 3
        Fixture.linked = True
        test_copy(command, env)
        Fixture.wrapper = False
        Fixture.offset = 10
        test_copy(extension, env)
        Fixture.document = False
        Fixture.role = "text"
        for mode in ("cancel", "timeout", "finished", "rapid", "success"):
            test_copy(command, env, mode)
        print("isolated AT-SPI and selection change tests passed")
    finally:
        daemon.terminate()
