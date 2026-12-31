"""Verify reservation and private inventory recovery on a real host and client."""
import argparse
from pathlib import Path
import subprocess
import time
import uuid


def run(executable):
    room = "alpha-rejoin-" + uuid.uuid4().hex[:12]
    folder = Path("Builds", room).resolve()
    folder.mkdir(parents=True)
    print("Reports", folder, flush=True)
    peers = {}

    def launch(role):
        args = [str(executable), "-batchmode", "-nographics", "-job-worker-count", "2",
                "-hodrRoom", room, "-hodrMode", role, "-hodrPlaytestReady", "2",
                "-hodrProfileTest", str(uuid.uuid4()),
                "-hodrResilienceControl", str(folder / f"{role}.control"),
                "-logFile", str(folder / f"{role}.log")]
        peers[role] = subprocess.Popen(args, creationflags=subprocess.CREATE_NO_WINDOW)

    def wait(role, marker, count=1, timeout=60):
        end = time.monotonic() + timeout
        while time.monotonic() < end:
            ready = False
            for name, peer in peers.items():
                log = folder / f"{name}.log"
                if peer.poll() is not None:
                    raise RuntimeError(f"{name} exited with {peer.returncode}")
                if not log.exists():
                    continue
                text = log.read_text(encoding="utf-8", errors="replace")
                for failure in ("[ResilienceCheck] FAIL", "Exception:", "Start failed:", "Spawn failed:"):
                    if failure in text:
                        raise RuntimeError(f"{name} {text[text.index(failure):][:250]}")
                if name == role:
                    ready = text.count(marker) >= count
            if ready:
                return
            time.sleep(.15)
        raise TimeoutError(f"{role} waiting for {marker} x{count}")

    def command(role, action):
        value = f"{time.monotonic_ns()} {action}"
        temp = folder / f"{role}.tmp"
        temp.write_text(value, encoding="ascii")
        for attempt in range(20):
            try:
                temp.replace(folder / f"{role}.control")
                break
            except PermissionError:
                if attempt == 19:
                    raise
                time.sleep(.05)
        wait(role, "[ResilienceCommand] DONE " + value, timeout=15)

    try:
        launch("host")
        wait("host", "[MatchLifecycle] round=0 state=Lobby")
        launch("client")
        wait("host", "state=Playing")
        command("host", "seed")
        time.sleep(1)
        command("client", "local-record")
        for count, action in enumerate(("death-drop", "drop"), 1):
            command("host", action)
            wait("host", "[Resilience] Reserved disconnected avatar", count)
            command("host", "reserved")
            wait("host", "[Resilience] Resumed reserved avatar", count)
            time.sleep(1)
            command("host", "resumed")
            command("client", "local-restored")
            print("PASS", action, "reservation, ownership, team, progression, gear and private bag")
    finally:
        for peer in peers.values():
            if peer.poll() is None:
                peer.kill()
            peer.wait(timeout=10)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("executable", type=Path)
    run(parser.parse_args().executable.resolve(strict=True))
