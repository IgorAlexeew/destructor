"""Build the three files consumed by deploy/receive.py in a temporary directory."""

from pathlib import Path
import sys
import tarfile
import tempfile
import zipfile


def check_zip(path, required):
    with zipfile.ZipFile(path) as archive:
        if not required.issubset(archive.namelist()) or archive.testzip() is not None:
            raise ValueError(f"Invalid {path.name}")


def package(server, windows, apk, output):
    if not (server / "Destructor.Api").is_file() or (server / "appsettings.Production.json").exists():
        raise ValueError("Expected a published API without deployment settings")
    check_zip(apk, {"AndroidManifest.xml", "classes.dex", "assets/index.html", "assets/app.js"})
    with tempfile.TemporaryDirectory(dir=output.parent) as temp:
        linux = Path(temp) / "destructor-linux-x64.tar.gz"
        desktop = Path(temp) / "destructor-windows-x64.zip"
        with tarfile.open(linux, "w:gz") as archive:
            archive.add(server, arcname=".")
        with zipfile.ZipFile(desktop, "w", zipfile.ZIP_DEFLATED) as archive:
            for file in sorted(windows.rglob("*")):
                if file.is_file() and file.suffix != ".pdb":
                    archive.write(file, file.relative_to(windows).as_posix())
        check_zip(desktop, {"Destructor.exe", "Destructor.dll", "coreclr.dll", "WebView2Loader.dll",
                            "Microsoft.Web.WebView2.WinForms.dll", "licenses/Manrope.txt", "licenses/Phosphor.txt"})
        with tarfile.open(output, "w", format=tarfile.USTAR_FORMAT) as release:
            release.add(linux, arcname=linux.name)
            release.add(desktop, arcname=desktop.name)
            release.add(apk, arcname="destructor-android.apk")


if __name__ == "__main__":
    package(*(Path(name).resolve(strict=False) for name in sys.argv[1:]))
