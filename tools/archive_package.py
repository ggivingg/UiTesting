#!/usr/bin/env python3
"""Create a stable UPM source archive with normalized tar/gzip metadata."""
from __future__ import annotations

import argparse
import gzip
import hashlib
import tarfile
from pathlib import Path


def archive(source: Path, destination: Path) -> str:
    source = source.resolve()
    destination.parent.mkdir(parents=True, exist_ok=True)
    with destination.open("wb") as raw:
        with gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=0, compresslevel=9) as compressed:
            with tarfile.open(fileobj=compressed, mode="w|", format=tarfile.PAX_FORMAT) as bundle:
                paths = [source, *sorted(
                    (path for path in source.rglob("*")
                     if "__pycache__" not in path.parts and path.suffix not in {".pyc", ".pyo"}),
                    key=lambda path: path.relative_to(source.parent).as_posix(),
                )]
                for path in paths:
                    relative = Path(source.name) if path == source else Path(source.name) / path.relative_to(source)
                    info = bundle.gettarinfo(str(path), arcname=relative.as_posix())
                    info.uid = 0
                    info.gid = 0
                    info.uname = ""
                    info.gname = ""
                    info.mtime = 0
                    if info.isfile():
                        with path.open("rb") as contents:
                            bundle.addfile(info, contents)
                    else:
                        bundle.addfile(info)
    return hashlib.sha256(destination.read_bytes()).hexdigest()


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    arguments = parser.parse_args()
    digest = archive(arguments.source, arguments.destination)
    print(f"sha256 {digest}  {arguments.destination}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
