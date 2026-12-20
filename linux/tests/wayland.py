"""An isolated ext-data-control peer. Only this socket reaches the child."""
import os
import socket
import struct
import subprocess


def word(n):
    return struct.pack("I", n)


def string(value):
    data = value.encode() + b"\0"
    return word(len(data)) + data + bytes(-len(data) % 4)


def event(obj, opcode, data):
    return word(obj) + word((8 + len(data)) << 16 | opcode) + data


def test_copy(command, env, mode="success"):
    parent, client = socket.socketpair()
    parent.settimeout(2)
    fd = client.fileno()
    with parent, client, subprocess.Popen(
        command, env={**env, "WAYLAND_SOCKET": str(fd)}, pass_fds=(fd,),
        stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True,
    ) as child:
        client.close()

        def request(expected=None, method=0):
            obj, header = struct.unpack("II", parent.recv(8, socket.MSG_WAITALL))
            assert (expected is None or obj == expected) and header & 65535 == method
            size = (header >> 16) - 8
            return parent.recv(size, socket.MSG_WAITALL) if size else b""

        def sync():
            callback, = struct.unpack("I", request(1))
            parent.sendall(event(callback, 0, word(0)) + event(1, 1, word(callback)))

        try:
            assert child.stdout.readline() == "eligible -2100 268 64 20\n"
            child.stdin.write("copy\n")
            child.stdin.flush()
            registry, = struct.unpack("I", request(1, 1))
            for n, interface in enumerate(["wl_seat", "ext_data_control_manager_v1"], 1):
                parent.sendall(event(registry, 0, word(n) + string(interface) + word(1)))
            sync()
            assert child.stdout.readline() == "validated\n"
            if mode == "timeout":
                assert child.wait(timeout=1) == 1 and child.stdout.read() == "dismiss\n"
                return
            child.stdin.write("commit\n")
            child.stdin.flush()
            assert child.stdout.readline() == "prepared\n"
            if mode == "cancel":
                child.stdin.close()
                assert child.wait(timeout=1) == 1 and child.stdout.read() == "dismiss\n"
                return
            child.stdin.write("publish\n")
            child.stdin.flush()
            seat, = struct.unpack("I", request(registry)[-4:])
            manager, = struct.unpack("I", request(registry)[-4:])
            device, target = struct.unpack("II", request(manager, 1))
            assert target == seat
            source, = struct.unpack("I", request(manager))
            mime = string("text/plain;charset=utf-8")
            assert {request(source) for _ in range(3)} == {mime, string("text/plain"), string("UTF8_STRING")}
            assert request(device, 0) == word(source)  # regular clipboard only
            if mode == "finished":
                parent.sendall(event(device, 2, b""))
                sync()
                assert child.wait(timeout=1) == 1 and child.stdout.read() == "dismiss\n"
                return
            # A data-control device receives offers, even for a write. The
            # helper must destroy the offer without requesting its contents.
            offer = 0xff000000
            parent.sendall(event(device, 0, word(offer)) + event(offer, 0, mime) + event(device, 1, word(offer)))
            sync()
            assert child.stdout.readline() == "copied\n"
            assert request(offer, 1) == b""
            read_fd, write_fd = os.pipe()
            with os.fdopen(read_fd, "rb") as reader:
                data = event(source, 0, mime)
                if mode == "rapid":
                    data += event(source, 1, b"")
                parent.sendmsg([data], [(socket.SOL_SOCKET, socket.SCM_RIGHTS, word(write_fd))])
                os.close(write_fd)
                assert reader.read() == b"sample"
            if mode != "rapid":
                parent.sendall(event(source, 1, b""))
            assert child.wait(timeout=2) == 0
            assert not child.stdout.read() and not child.stderr.read()
        finally:
            child.kill()
    print("isolated Wayland clipboard ownership and cancellation passed")
