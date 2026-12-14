"""QuickLook native IPC smoke test; use --fixture-only without the Windows build."""

import argparse
import os
from pathlib import Path
import shutil
import struct
import subprocess
import tempfile
import time
import uuid

ROOT = Path(__file__).resolve().parent
EXE_PATH = ROOT / "3dmaster-preview/build/Release/3dmaster-preview.exe"
TEST_MODEL = ROOT / "test_model.stl"


def verify_test_model(model):
    try:
        size = model.stat().st_size
        with model.open("rb") as stream:
            header = stream.read(84)
        if len(header) != 84:
            return False
        (triangles,) = struct.unpack_from("<I", header, 80)
        return triangles > 0 and size == 84 + triangles * 50
    except OSError:
        return False


class PipeLines:
    def __init__(self, read_available):
        self._read_available = read_available
        self._buffer = bytearray()

    def read_line(self, timeout):
        deadline = time.monotonic() + timeout
        while True:
            end = self._buffer.find(b"\n")
            if end >= 0:
                line = self._buffer[:end]
                del self._buffer[:end + 1]
                return line.decode("utf-8").strip()
            if time.monotonic() >= deadline:
                raise TimeoutError("Timed out waiting for native preview reply")
            data = self._read_available()
            if data:
                self._buffer.extend(data)
            else:
                time.sleep(0.02)


def run_preview(exe, rapid_switch=False):
    import pywintypes
    import win32file
    import win32pipe

    name = "3dmaster_quicklook_test_" + uuid.uuid4().hex
    proc = subprocess.Popen([str(exe), "--pipe", name], cwd=exe.parent)
    handle = None
    try:
        deadline = time.monotonic() + 8
        while True:
            try:
                handle = win32file.CreateFile(
                    rf"\\.\pipe\{name}",
                    win32file.GENERIC_READ | win32file.GENERIC_WRITE,
                    0, None, win32file.OPEN_EXISTING, 0, None,
                )
                break
            except pywintypes.error as err:
                if err.winerror not in (2, 231):
                    raise
                if proc.poll() is not None:
                    raise RuntimeError(f"Preview exited during startup ({proc.returncode})") from err
                if time.monotonic() >= deadline:
                    raise TimeoutError("Preview pipe did not become available") from err
                time.sleep(0.05)

        def read_available():
            _, available, _ = win32pipe.PeekNamedPipe(handle, 0)
            if available:
                return win32file.ReadFile(handle, min(available, 4096))[1]
            if proc.poll() is not None:
                raise RuntimeError(f"Preview exited while awaiting reply ({proc.returncode})")
            return b""

        replies = PipeLines(read_available)

        def send(command):
            win32file.WriteFile(handle, (command + "\n").encode("utf-8"))

        def expect(expected):
            actual = replies.read_line(8)
            if actual != expected:
                raise RuntimeError(f"Expected {expected!r}, got {actual!r}")

        send("PING")
        expect("PONG")
        # The no-window smoke run must not mistake an invalid HWND for attachment.
        send("ATTACH 0")
        expect("ATTACH_FAILED")
        send(f"LOAD 1 {TEST_MODEL}")
        expect("LOADED 1 OK")

        if rapid_switch:
            # Check the newest generation receives a success reply. A tiny fixture
            # cannot guarantee the previous load was still in progress.
            with tempfile.TemporaryDirectory(prefix="quicklook-smoke-") as tmp:
                second_model = Path(tmp) / "second model.stl"
                shutil.copyfile(TEST_MODEL, second_model)
                send(f"LOAD 2 {TEST_MODEL}")
                send(f"LOAD 3 {second_model}")
                reply = replies.read_line(8)
                if reply.startswith("LOADED 2 "):
                    reply = replies.read_line(8)
                if reply != "LOADED 3 OK":
                    raise RuntimeError(f"Latest model did not load: {reply!r}")
                send("CLEAR")
                expect("CLEARED")
        else:
            send("CLEAR")
            expect("CLEARED")

        send("QUIT")
        result = proc.wait(timeout=5)
        if result != 0:
            raise RuntimeError(f"Preview exited with {result}")
    finally:
        try:
            if handle is not None:
                win32file.CloseHandle(handle)
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait(timeout=5)


def main(integration=False):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fixture-only", action="store_true", help="Validate the STL without starting the daemon")
    parser.add_argument("--exe", type=Path, default=EXE_PATH, help="Path to a runnable Windows preview executable")
    args = parser.parse_args()

    if not verify_test_model(TEST_MODEL):
        print(f"FAIL: Invalid or missing binary STL fixture: {TEST_MODEL}")
        return 1
    print("PASS: Binary STL fixture is valid.")
    if args.fixture_only:
        print("NOT RUN: Windows native preview (fixture-only mode).")
        return 0
    if os.name != "nt":
        print("NOT RUN: Windows native preview requires Windows. Use --fixture-only for fixture validation.")
        return 1
    exe = args.exe.resolve()
    if not exe.is_file():
        print(f"NOT RUN: Native preview executable missing: {exe}")
        return 1
    try:
        run_preview(exe, rapid_switch=integration)
    except (OSError, ImportError, RuntimeError, subprocess.SubprocessError) as err:
        print(f"FAIL: {err}")
        return 1
    print("PASS: Windows native preview IPC checks passed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
