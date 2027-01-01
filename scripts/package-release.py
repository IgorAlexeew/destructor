"""Build the API and clients. sign-updates.py appends the signed update description."""

from pathlib import Path
import sys
import tarfile
import tempfile
import zipfile

import windows_installer


def check_zip(path, required):
    with zipfile.ZipFile(path) as archive:
        if not required.issubset(archive.namelist()) or archive.testzip() is not None:
            raise ValueError(f"Invalid {path.name}")


def package(server, windows, apk, bootstrapper, version, output):
    if not (server / "Destructor.Api").is_file() or (server / "appsettings.Production.json").exists():
        raise ValueError("Expected a published API without deployment settings")
    check_zip(apk, {"AndroidManifest.xml", "classes.dex", "assets/index.html", "assets/app.js", "assets/update-key.pub"})
    with tempfile.TemporaryDirectory(dir=output.parent) as temp:
        linux = Path(temp) / "destructor-linux-x64.tar.gz"
        desktop = Path(temp) / "destructor-setup-x64.exe"
        with tarfile.open(linux, "w:gz") as archive:
            archive.add(server, arcname=".")
        windows_installer.build(windows, bootstrapper, version, desktop)
        with tarfile.open(output, "w", format=tarfile.USTAR_FORMAT) as release:
            release.add(linux, arcname=linux.name)
            release.add(desktop, arcname=desktop.name)
            release.add(apk, arcname="destructor-android.apk")


if __name__ == "__main__":
    server, windows, apk, bootstrapper, version, output = sys.argv[1:]
    package(Path(server), Path(windows), Path(apk), Path(bootstrapper), version, Path(output))
