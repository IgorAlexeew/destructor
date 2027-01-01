"""Build the download page and switch the two public clients as one release."""

from base64 import b64decode, b64encode
import hashlib
import json
import subprocess
from pathlib import Path
import re
import shutil
import tempfile

WINDOWS = "destructor-setup-x64.exe"
LEGACY_WINDOWS = "destructor-windows-x64.zip"
ANDROID = "destructor-android.apk"
CLIENTS = (WINDOWS, ANDROID)
UPDATES = "updates.json"


def verify_updates(folder, site):
    """Match both packages to the signed description before storage and activation."""
    path = folder / UPDATES
    if path.is_symlink() or not 1 <= path.stat().st_size <= 8192:
        raise ValueError("Invalid update description")
    try:
        envelope = json.loads(path.read_bytes())
        payload = b64decode(envelope["payload"], validate=True)
        signature = b64decode(envelope["signature"], validate=True)
        with tempfile.NamedTemporaryFile() as temp:
            temp.write(signature)
            temp.flush()
            result = subprocess.run(["openssl", "dgst", "-sha256", "-verify", site / "update-key.pub",
                                     "-signature", temp.name], input=payload, capture_output=True, timeout=10)
        if result.returncode or len(signature) != 384:
            raise ValueError("Invalid update signature")
        manifest = json.loads(payload)
        if manifest["format"] != 1:
            raise ValueError("Unsupported update format")
        for system, name in (("windows", WINDOWS), ("android", ANDROID)):
            entry = manifest[system]
            package = folder / name
            with package.open("rb") as stream:
                checksum = hashlib.file_digest(stream, "sha256").hexdigest()
            if entry["size"] != package.stat().st_size or entry["sha256"] != checksum:
                raise ValueError("Update does not match package")
        major, minor, run, attempt = map(int, manifest["windows"]["version"].split("."))
        code = run * 100 + attempt
        if not (1 <= attempt < 100 and 1 <= run <= 65534 and manifest["android"]["versionCode"] == code
                and manifest["android"]["version"] == f"{major}.{minor}.{code}"):
            raise ValueError("Inconsistent client versions")
    except (TypeError, KeyError) as error:
        raise ValueError("Malformed update description") from error


def clients_for(folder):
    """Allow rollback to a stored ZIP release. Incoming bundles must use the installer."""
    windows = [name for name in (WINDOWS, LEGACY_WINDOWS) if (folder / name).is_file()]
    if len(windows) != 1:
        raise ValueError("Expected exactly one Windows package")
    # The first releases predate signed update descriptions. Preserve their exact checksum order.
    return (windows[0], ANDROID, UPDATES) if (folder / UPDATES).exists() else (windows[0], ANDROID)


def template():
    """Package the app's local fonts, their licence and the website artwork at install time."""
    deploy = Path(__file__).resolve().parent
    web = deploy / "downloads"
    ui = deploy.parent / "clients" / "ui"
    base = (ui / "base.css").read_text(encoding="utf-8")
    fonts = re.findall(r"@font-face\s*\{[^}]+\}", base)
    if not fonts or not all("data:font/woff2" in font for font in fonts):
        raise ValueError("Expected embedded UI fonts")
    licence = (ui / "licenses" / "Manrope.txt").read_text(encoding="utf-8")
    css = (web / "site.css").read_text(encoding="utf-8")
    page = (web / "index.html").read_text(encoding="utf-8")
    for image in ("panel", "phone"):
        png = (web / f"{image}.png").read_bytes()
        page = page.replace("{{" + image + "_png}}", "data:image/png;base64," + b64encode(png).decode("ascii"))
    return (page.replace("/* styles */", "\n".join([f"/* {licence} */", *fonts, css]))
            .replace("<!-- fjord -->", (web / "fjord.svg").read_text(encoding="utf-8"))
            .replace("<!-- qr -->", (web / "phone.svg").read_text(encoding="utf-8")))


def size_label(size):
    if size < 1_000_000:
        return f"{max(1, round(size / 1000))}\u00a0КБ"
    return f"{size / 1_000_000:.1f}".replace(".", ",") + "\u00a0МБ"


def render(page, release, clients):
    commit = release.split("-")[0]
    if not re.fullmatch("[0-9a-f]{40}", commit):
        raise ValueError("Invalid source revision")
    page = page.replace("{{commit}}", commit).replace("{{short}}", commit[:7])
    windows = WINDOWS if WINDOWS in clients else LEGACY_WINDOWS
    for name in (windows, ANDROID):
        if f'href="/{name}"' not in page:
            raise ValueError("Missing client link")
        size, checksum = clients[name]
        key = "android" if name == ANDROID else "windows"
        page = page.replace("{{" + key + "_size}}", size_label(size))
        page = page.replace("{{" + key + "_sha256}}", checksum)
    if "{{" in page:
        raise ValueError("Unresolved download page field")
    return page


def publish(folder, site):
    """Expose only the verified client pair. Never serve files from the private artifact store."""
    names = clients_for(folder)
    source_page = "legacy-zip.html" if LEGACY_WINDOWS in names else "template.html"
    page = (site / source_page).read_text(encoding="utf-8")
    public = site / "public"
    current = public / "current"
    previous = current.resolve(strict=True) if current.is_symlink() else None
    if previous and (previous.parent != public.resolve() or not previous.name.startswith("clients-")):
        raise ValueError("Unexpected client directory")

    manifest = (folder / "SHA256SUMS").read_text(encoding="ascii").splitlines()
    staging = Path(tempfile.mkdtemp(prefix="clients-", dir=public))
    pending = public / ".next"
    try:
        clients = {}
        for name in names:
            source, target = folder / name, staging / name
            if source.is_symlink() or not source.is_file():
                raise ValueError("Missing client package")
            shutil.copyfile(source, target)
            with target.open("rb") as stream:
                checksum = hashlib.file_digest(stream, "sha256").hexdigest()
            if f"{checksum}  {name}" not in manifest:
                raise ValueError("Client checksum mismatch")
            clients[name] = (target.stat().st_size, checksum)
        if UPDATES in names:
            verify_updates(staging, site)
        (staging / "index.html").write_text(render(page, folder.name, clients), encoding="utf-8")
        staging.chmod(0o750)
        pending.unlink(missing_ok=True)
        pending.symlink_to(staging.name, target_is_directory=True)
        pending.replace(current)
    except Exception:
        pending.unlink(missing_ok=True)
        shutil.rmtree(staging)
        raise
    if previous:
        # Cleanup must not roll back an API whose public files already switched.
        shutil.rmtree(previous, ignore_errors=True)


if __name__ == "__main__":
    print(template(), end="")
