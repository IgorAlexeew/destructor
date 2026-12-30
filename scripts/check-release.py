"""Exercise the server receiver against real packages without touching systemd."""

from hashlib import file_digest
from io import BytesIO
from pathlib import Path
import subprocess
import sys
import tempfile
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "deploy"))
import receive  # Linux-only receiver


def verify(archive):
    release = "f" * 40 + "-1-1"
    with tempfile.TemporaryDirectory() as work:
        base = Path(work)
        (base / "artifacts").mkdir()
        (base / "releases").mkdir()
        with archive.open("rb") as stream:
            checksum = file_digest(stream, "sha256").hexdigest()
        with archive.open("rb") as stream:
            receive.receive(f"store {release} {checksum}", stream, base)
        folder = base / "artifacts" / release
        subprocess.run(["sha256sum", "--check", "SHA256SUMS"], cwd=folder, check=True)
        config = BytesIO(b'{"clientId":"testclient","clientSecret":"fixture-only"}')
        with patch("receive.service") as service, patch("receive.verify") as health:
            receive.receive(f"activate {release}", config, base)
            service.assert_called_once_with("restart")
            health.assert_called_once_with(release)
        current = (base / "current").resolve(strict=True)
        if any((current / name).exists() for name in (receive.WINDOWS, receive.ANDROID)):
            raise ValueError("A client package ended up in the running API directory")
        subprocess.run([sys.executable, Path(__file__).with_name("smoke-server.py"), current, release], check=True)


if __name__ == "__main__":
    verify(Path(sys.argv[1]))
