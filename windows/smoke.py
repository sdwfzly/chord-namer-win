"""Run the release EXE with no arguments on its own non-interactive Windows desktop."""
import ctypes as c
from ctypes.wintypes import DWORD, HANDLE, LPWSTR, RECT, HWND, BOOL, LPARAM
from pathlib import Path
import shutil
import tempfile
import time
import uuid


class Startup(c.Structure):
    _fields_ = [("cb", DWORD), ("reserved", LPWSTR), ("desktop", LPWSTR), ("title", LPWSTR),
                ("metrics", DWORD * 8), ("reserved2", c.c_void_p), ("stdio", HANDLE * 3)]


class Process(c.Structure):
    _fields_ = [("process", HANDLE), ("thread", HANDLE), ("pid", DWORD), ("tid", DWORD)]


user = c.WinDLL("user32", use_last_error=True)
kernel = c.WinDLL("kernel32", use_last_error=True)
user.CreateDesktopW.restype = HANDLE
callback = c.WINFUNCTYPE(BOOL, HWND, LPARAM)
root = Path(__file__).resolve().parent.parent
binary = root / "release/Windows-x64/Chord Namer.exe"


def launch(path):
    name = "ChordNamerTest" + uuid.uuid4().hex
    desktop = HANDLE(user.CreateDesktopW(name, None, None, 0, 0x1ff, None))
    if not desktop:
        raise c.WinError(c.get_last_error())
    info = Startup(cb=c.sizeof(Startup), desktop=name)
    proc = Process()
    windows = []

    @callback
    def inspect(hwnd, _):
        pid = DWORD()
        user.GetWindowThreadProcessId(HWND(hwnd), c.byref(pid))
        if pid.value == proc.pid and user.IsWindowVisible(HWND(hwnd)):
            title = c.create_unicode_buffer(256)
            user.GetWindowTextW(HWND(hwnd), title, len(title))
            if title.value == "Chord Namer":
                windows.append(HWND(hwnd))
        return True

    try:
        if not kernel.CreateProcessW(str(path), None, None, None, False, 0, None, str(path.parent),
                                     c.byref(info), c.byref(proc)):
            raise c.WinError(c.get_last_error())
        handle = HANDLE(proc.process)
        for _ in range(150):
            user.EnumDesktopWindows(desktop, inspect, 0)
            if windows or kernel.WaitForSingleObject(handle, 100) == 0:
                break
        if not windows:
            raise RuntimeError("No Chord Namer window on isolated desktop")
        window = windows[0]
        time.sleep(.6)
        rect = RECT()
        user.GetClientRect(window, c.byref(rect))
        print("Client size in pixels:", rect.right, rect.bottom)
        if rect.right < 650 or rect.bottom < 300:
            raise RuntimeError("Unexpected content size")
        # Only address the application's own window on the private desktop.
        user.PostMessageW(window, 0x10, 0, 0)
        if kernel.WaitForSingleObject(handle, 6000) != 0:
            raise RuntimeError("Window did not close")
        code = DWORD()
        kernel.GetExitCodeProcess(handle, c.byref(code))
        if code.value != 0:
            raise RuntimeError("Exit code: " + str(code.value))
        print("PASS: normal startup and close in isolated desktop")
    finally:
        if proc.process:
            if kernel.WaitForSingleObject(HANDLE(proc.process), 0) == 258:
                kernel.TerminateProcess(HANDLE(proc.process), 1)
                kernel.WaitForSingleObject(HANDLE(proc.process), 3000)
            kernel.CloseHandle(HANDLE(proc.thread))
            kernel.CloseHandle(HANDLE(proc.process))
        user.CloseDesktop(desktop)


with tempfile.TemporaryDirectory(prefix="和弦 便携 ") as folder:
    exe = Path(shutil.copy2(binary, folder))
    launch(exe)
    if list(exe.parent.iterdir()) != [exe]:
        raise RuntimeError("Unexpected files in portable directory")
    print("PASS: clean folder contains only the EXE")
