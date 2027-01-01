"""Exercise the server receiver against real packages without touching systemd."""

from hashlib import file_digest
from io import BytesIO
from pathlib import Path
import subprocess
import sys
import tempfile
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "deploy"))
import destructor_downloads as downloads
import receive  # Linux-only receiver


def verify(archive, public_key):
    release = "f" * 40 + "-1-1"
    with tempfile.TemporaryDirectory() as work:
        base = Path(work)
        (base / "artifacts").mkdir()
        (base / "releases").mkdir()
        site = base / "site"
        (site / "public").mkdir(parents=True)
        (site / "update-key.pub").write_bytes(public_key.read_bytes())
        (site / "template.html").write_text(downloads.template(), encoding="utf-8")
        with archive.open("rb") as stream:
            checksum = file_digest(stream, "sha256").hexdigest()
        with archive.open("rb") as stream:
            receive.receive(f"store {release} {checksum}", stream, base, site)
        folder = base / "artifacts" / release
        subprocess.run(["sha256sum", "--check", "SHA256SUMS"], cwd=folder, check=True)
        config = BytesIO(b'{"clientId":"testclient","clientSecret":"fixture-only"}')
        with patch("receive.service") as service, patch("receive.verify") as health:
            receive.receive(f"activate {release}", config, base, site)
            service.assert_called_once_with("restart")
            health.assert_called_once_with(release)
        public = (site / "public" / "current").resolve(strict=True)
        if {path.name for path in public.iterdir()} != {"index.html", *downloads.CLIENTS, downloads.UPDATES}:
            raise ValueError("Unexpected public downloads")
        for name in (*downloads.CLIENTS, downloads.UPDATES):
            if receive.digest(public / name) != receive.digest(folder / name):
                raise ValueError("Published client checksum mismatch")
        current = (base / "current").resolve(strict=True)
        if any((current / name).exists() for name in (receive.WINDOWS, receive.ANDROID)):
            raise ValueError("A client package ended up in the running API directory")
        subprocess.run([sys.executable, Path(__file__).with_name("smoke-server.py"), current, release], check=True)


if __name__ == "__main__":
    key = Path(sys.argv[2]) if len(sys.argv) > 2 else Path(__file__).resolve().parents[1] / "clients/ui/update-key.pub"
    verify(Path(sys.argv[1]), key)
