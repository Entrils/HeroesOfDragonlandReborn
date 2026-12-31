"""Package the Windows Development player with local feedback enabled."""
import argparse
import hashlib
from pathlib import Path
import zipfile


def digest(path):
    checksum = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            checksum.update(chunk)
    return checksum.hexdigest()


def package(root):
    root = root.resolve(strict=True)
    report = (root / "build-result.txt").read_text(encoding="utf-8-sig").strip()
    if not report.startswith("Development ") or "| Succeeded | 0 errors |" not in report:
        raise ValueError("A successful Development build is required")
    files = [root / name for name in (
        "Dragonland.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe",
        "dstorage.dll", "dstoragecore.dll", "WinPixEventRuntime.dll")]
    for name in ("Dragonland_Data", "MonoBleedingEdge", "D3D12"):
        folder = root / name
        if not folder.is_dir():
            raise FileNotFoundError(folder)
        files.extend(sorted(p for p in folder.rglob("*") if p.is_file()
                            and p.suffix.lower() not in {".pdb", ".mdb", ".log", ".tmp", ".bak"}))
    for path in files:
        if not path.is_file() or path.resolve() != path:
            raise ValueError(f"Missing or redirected player file: {path}")
    if root / "Dragonland_Data/Managed/Assembly-CSharp.dll" not in files:
        raise ValueError("Missing game assembly")
    manifest = "".join(f"{digest(p)}  {p.relative_to(root).as_posix()}\n" for p in files)
    build_id = hashlib.sha256(manifest.encode()).hexdigest()[:12]
    archive = root.parent / f"Dragonland-ClosedAlpha-Win64-{build_id}.zip"
    instructions = Path(__file__).resolve().parents[1] / "Documentation/ClosedAlphaTesters.md"
    with zipfile.ZipFile(archive, "x", zipfile.ZIP_DEFLATED, compresslevel=3) as out:
        out.writestr("BUILD.txt", f"{build_id}\n{report}\n")
        out.writestr("SHA256SUMS.txt", manifest)
        out.write(instructions, "README-RU.txt")
        for path in files:
            out.write(path, path.relative_to(root).as_posix())
    with zipfile.ZipFile(archive) as check:
        damaged = check.testzip()
        if damaged:
            raise ValueError(f"Damaged archive entry: {damaged}")
    checksum = digest(archive)
    archive.with_suffix(".zip.sha256").write_text(f"{checksum}  {archive.name}\n", encoding="ascii")
    print(f"Verified {len(files)} player files. {archive} ({archive.stat().st_size} bytes) SHA256 {checksum}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("build", type=Path)
    package(parser.parse_args().build)
