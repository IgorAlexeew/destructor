#!/usr/bin/python3
"""Store a verified release or activate its API and publish its two clients."""

import fcntl
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import time
from http.client import HTTPException
from urllib.request import ProxyHandler, build_opener

from destructor_downloads import ANDROID, WINDOWS, UPDATES, clients_for, publish, verify_updates

BASE = Path("/opt/destructor")
SITE = Path("/srv/destructor")
BUNDLE = "destructor-linux-x64.tar.gz"
PACKAGES = (BUNDLE, WINDOWS, ANDROID, UPDATES)
RELEASE_ID = re.compile(r"[0-9a-f]{40}-[1-9][0-9]{0,19}-[1-9][0-9]{0,5}")
CONFIG = "appsettings.Production.json"
MAX_UPLOAD = 250 * 1024 * 1024


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def checksums(directory):
    return "".join(f"{digest(directory / name)}  {name}\n" for name in (BUNDLE, *clients_for(directory)))


def split_packages(archive, directory):
    remaining = set(PACKAGES)
    total = 0
    with tarfile.open(archive, "r:") as bundle:
        for member in bundle:
            total += member.size
            if (member.name not in remaining or not member.isfile() or member.issparse()
                    or member.size <= 0 or total > MAX_UPLOAD):
                raise ValueError("Invalid release contents")
            remaining.remove(member.name)
            with bundle.extractfile(member) as source, (directory / member.name).open("xb") as target:
                shutil.copyfileobj(source, target, 1024 * 1024)
    if remaining:
        raise ValueError("Incomplete release")
    with (directory / WINDOWS).open("rb") as installer:
        if installer.read(2) != b"MZ":
            raise ValueError("Invalid Windows installer")


def store(base, release, expected, stream, site):
    if not re.fullmatch(r"[a-f0-9]{64}", expected):
        raise ValueError("Invalid checksum")
    folder = base / "artifacts"
    target = folder / release
    if target.exists():
        raise ValueError("This release already exists")

    staging = Path(tempfile.mkdtemp(dir=folder))
    try:
        archive = staging / ".upload.tar"
        size = 0
        with archive.open("xb") as output:
            while chunk := stream.read(1024 * 1024):
                size += len(chunk)
                if size > MAX_UPLOAD:
                    raise ValueError("Upload exceeds the file size limit")
                output.write(chunk)
        if not size or digest(archive) != expected:
            raise ValueError("Upload checksum mismatch")
        split_packages(archive, staging)
        archive.unlink()
        verify_updates(staging, site)
        (staging / "SHA256SUMS").write_text(checksums(staging), encoding="ascii")
        staging.rename(target)
    finally:
        if staging.is_dir():
            shutil.rmtree(staging)


def unpack(archive, staging):
    total = 0
    with tarfile.open(archive, "r:gz") as bundle:
        for index, member in enumerate(bundle):
            total += member.size
            if index > 2048 or total > MAX_UPLOAD * 3:
                raise ValueError("Unexpected archive size")
            if not (member.isfile() or member.isdir()):
                raise ValueError("Expected ordinary files and directories")
            path = Path(member.name)
            if path.is_absolute() or ".." in path.parts:
                raise ValueError("Invalid archive path")
            if path == Path("."):
                continue
            # The API and publisher are distinct users in the same group.
            # The runner's file modes must not decide whether the API can start.
            entry = member.replace(mode=0o750 if member.isdir() else 0o640)
            bundle.extract(entry, staging, filter="data")
    binary = staging / "Destructor.Api"
    if not binary.is_file():
        raise ValueError("The server executable is missing")
    binary.chmod(0o750)


def settings(release, stream):
    payload = stream.read(2049)
    if len(payload) > 2048:
        raise ValueError("Deployment settings exceed the size limit")
    try:
        values = json.loads(payload)
    except ValueError:
        raise ValueError("Invalid deployment settings") from None
    if not isinstance(values, dict) or set(values) != {"clientId", "clientSecret"}:
        raise ValueError("Expected Yandex client ID and client secret")
    client = values["clientId"]
    secret = values["clientSecret"]
    if not isinstance(client, str) or not re.fullmatch(r"[a-zA-Z0-9]{8,128}", client):
        raise ValueError("Invalid Yandex client ID")
    if not isinstance(secret, str) or not re.fullmatch(r"[!-~]{1,512}", secret):
        raise ValueError("Invalid Yandex client secret")
    return {
        "Yandex": {
            "ClientId": client,
            "ClientSecret": secret,
            "RedirectUri": "https://destructor.lucerna-studio.ru/api/v1/auth/yandex/callback",
        },
        "Deployment": {"Release": release},
    }


def service(action):
    subprocess.run(["/usr/bin/sudo", "-n", "/usr/bin/systemctl", action, "destructor.service"],
                   check=True, timeout=40, stdin=subprocess.DEVNULL)


def verify(release):
    local = build_opener(ProxyHandler({}))
    for _ in range(25):
        try:
            with local.open("http://127.0.0.1:5187/health", timeout=1) as response:
                info = json.load(response)
            if isinstance(info, dict) and info.get("status") == "ok" and info.get("release") == release:
                return
        except (OSError, ValueError, HTTPException):
            pass
        time.sleep(0.6)
    raise RuntimeError("The selected release failed its health check")


def point_to(base, directory):
    link = base / ".next"
    link.unlink(missing_ok=True)
    link.symlink_to(directory.relative_to(base), target_is_directory=True)
    link.replace(base / "current")


def activate(base, release, config, site):
    folder = base / "artifacts" / release
    archive = folder / BUNDLE
    if (folder / "SHA256SUMS").read_text(encoding="ascii") != checksums(folder):
        raise ValueError("Stored archive checksum mismatch")

    current = base / "current"
    previous = current.resolve(strict=True) if current.is_symlink() else None
    if previous and previous.parent != base / "releases":
        raise ValueError("Unexpected current release path")

    staging = Path(tempfile.mkdtemp(prefix=release + ".", dir=base / "releases"))
    try:
        unpack(archive, staging)
        # Production settings come from the activation request, never from a package.
        with (staging / CONFIG).open("x", encoding="utf-8") as settings_file:
            json.dump(config, settings_file)
        staging.chmod(0o750)
        point_to(base, staging)
    except Exception:
        shutil.rmtree(staging)
        raise

    try:
        service("restart")
        verify(release)
        publish(folder, site)
    except Exception:
        if previous:
            point_to(base, previous)
            service("restart")
            verify(previous.name.split(".")[0])
            print("Previous API release restored.", file=sys.stderr)
        else:
            service("stop")
            current.unlink()
        shutil.rmtree(staging)
        raise

    if previous:
        # Keep the old credentials only while automatic rollback is possible.
        (previous / CONFIG).unlink(missing_ok=True)


def receive(command, stream, base, site):
    parts = command.split()
    if len(parts) < 2 or not RELEASE_ID.fullmatch(parts[1]):
        raise ValueError("Invalid release ID")
    action, release, *args = parts
    os.umask(0o027)
    with (base / ".delivery.lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        if action == "store" and len(args) == 1:
            store(base, release, args[0], stream, site)
        elif action == "activate" and not args:
            activate(base, release, settings(release, stream), site)
        else:
            raise ValueError("Unknown delivery action")
    print(f"{action} OK {release}")


if __name__ == "__main__":
    try:
        receive(os.environ.get("SSH_ORIGINAL_COMMAND", ""), sys.stdin.buffer, BASE, SITE)
    except (OSError, ValueError, tarfile.TarError, RuntimeError, subprocess.SubprocessError) as error:
        print(f"Delivery failed: {error}", file=sys.stderr)
        sys.exit(1)
