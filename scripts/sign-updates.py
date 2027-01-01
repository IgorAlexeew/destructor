"""Append a signed, size-bounded description of the two already built clients."""

import argparse
import base64
import hashlib
from io import BytesIO
import json
import os
from pathlib import Path
import subprocess
import tarfile
import tempfile


def describe(archive, name, version):
    member = archive.getmember(name)
    with archive.extractfile(member) as content:
        digest = hashlib.file_digest(content, "sha256").hexdigest()
    return {"version": version, "size": member.size, "sha256": digest}


def sign(archive_path, version, test_public_key):
    major, minor, run, attempt = map(int, version.split("."))
    if not (1 <= attempt < 100 and 1 <= run <= 65534):
        raise ValueError("Build number outside the shared client version range")
    code = run * 100 + attempt
    encoded = os.environ.pop("DESTRUCTOR_UPDATE_KEY", "")
    with tarfile.open(archive_path, "r:") as archive:
        if "updates.json" in archive.getnames():
            raise ValueError("Release already signed")
        windows = describe(archive, "destructor-setup-x64.exe", version)
        android = describe(archive, "destructor-android.apk", f"{major}.{minor}.{code}")
    with tempfile.TemporaryDirectory() as temp:
        key = Path(temp) / "key.der"
        if test_public_key:
            if encoded:
                raise ValueError("Unexpected deployment key for a test build")
            subprocess.run(["openssl", "genpkey", "-algorithm", "RSA", "-pkeyopt", "rsa_keygen_bits:3072",
                            "-outform", "DER", "-out", key], check=True, stderr=subprocess.PIPE)
            subprocess.run(["openssl", "pkey", "-inform", "DER", "-in", key, "-pubout",
                            "-out", test_public_key], check=True)
        else:
            if not encoded:
                raise ValueError("Missing DESTRUCTOR_UPDATE_KEY")
            with key.open("xb") as file:
                key.chmod(0o600)
                file.write(base64.b64decode(encoded, validate=True))
        android["versionCode"] = code
        payload = json.dumps({"format": 1, "windows": windows, "android": android},
                             separators=(",", ":"), sort_keys=True).encode("ascii")
        signature = subprocess.run(["openssl", "dgst", "-sha256", "-keyform", "DER", "-sign", key],
                                   input=payload, stdout=subprocess.PIPE, check=True).stdout
        envelope = json.dumps({"payload": base64.b64encode(payload).decode("ascii"),
                               "signature": base64.b64encode(signature).decode("ascii")}).encode("ascii")
    with tarfile.open(archive_path, "a") as archive:
        member = tarfile.TarInfo("updates.json")
        member.size = len(envelope)
        archive.addfile(member, BytesIO(envelope))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("archive", type=Path)
    parser.add_argument("version")
    parser.add_argument("--test-public-key", type=Path)
    args = parser.parse_args()
    sign(args.archive, args.version, args.test_public_key)
