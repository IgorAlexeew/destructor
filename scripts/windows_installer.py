"""Build the per-user Windows installer on Linux and verify its unpacked payload."""

from hashlib import file_digest
from pathlib import Path
import re
import subprocess
import sys
import tempfile

SCRIPT = Path(__file__).resolve().parents[1] / "clients/windows/installer/destructor.nsi"
WEBVIEW_SHA256 = "63e5bf691a7ef836950a28ab98dca63a0572bdadabe15a69588e61cf7f1812a1"
REQUIRED = {"Destructor.exe", "Destructor.dll", "Destructor.runtimeconfig.json", "coreclr.dll",
            "WebView2Loader.dll", "Microsoft.Web.WebView2.WinForms.dll", "Microsoft.Windows.SDK.NET.dll",
            "WinRT.Runtime.dll", "licenses/Manrope.txt", "licenses/Phosphor.txt"}


def digest(path):
    with path.open("rb") as stream:
        return file_digest(stream, "sha256").hexdigest()


def manifest(publish):
    files = {}
    for file in sorted(publish.rglob("*")):
        relative = file.relative_to(publish)
        if file.is_symlink() or any(not re.fullmatch(r"[\w.+-]+", part, re.ASCII) for part in relative.parts):
            raise ValueError(f"Unexpected publish path: {relative}")
        if file.is_file() and file.suffix.lower() != ".pdb":
            files[relative.as_posix()] = digest(file)
    if not REQUIRED.issubset(files) or "Uninstall.exe" in files:
        raise ValueError("Incomplete or unexpected Windows publish directory")
    return files


def removal_macro(files):
    # List the installed files individually so a user-created file is never removed recursively.
    lines = ["!macro RemoveApp directory"]
    folders = set()
    for path in [*files, "Uninstall.exe"]:
        name = path.replace("/", "\\")
        lines.append('  Delete "${directory}\\' + name + '"')
        folders.update(Path(path).parents)
    for folder in sorted(folders, key=lambda p: (-len(p.parts), p)):
        name = "\\" + str(folder).replace("/", "\\") if folder.parts else ""
        lines.append('  RMDir "${directory}' + name + '"')
    return "\n".join([*lines, "!macroend", ""])


def verify(installer, files, scratch):
    subprocess.run(["7z", "x", "-y", "-o" + str(scratch), installer], check=True, stdout=subprocess.DEVNULL)
    executable, = scratch.rglob("Destructor.exe")
    bootstrapper, = scratch.rglob("MicrosoftEdgeWebview2Setup.exe")
    if digest(bootstrapper) != WEBVIEW_SHA256:
        raise ValueError("Unexpected WebView2 bootstrapper inside installer")
    for name, checksum in files.items():
        if digest(executable.parent / name) != checksum:
            raise ValueError(f"Incorrect installer payload: {name}")
    print(f"Verified installer with {len(files)} application files and the WebView2 bootstrapper")


def build(publish, bootstrapper, version, output):
    if not re.fullmatch(r"\d{1,5}(\.\d{1,5}){3}", version, re.ASCII) or any(
            int(part) > 65535 for part in version.split(".")):
        raise ValueError("Invalid Windows product version")
    if digest(bootstrapper) != WEBVIEW_SHA256:
        raise ValueError("Incorrect Microsoft WebView2 bootstrapper checksum")
    files = manifest(publish)
    with tempfile.TemporaryDirectory() as temp:
        remove = Path(temp) / "remove.nsh"
        remove.write_text(removal_macro(files), encoding="utf-8")
        subprocess.run(["makensis", "-INPUTCHARSET", "UTF8", "-WX", "-V2", f"-DOUTPUT={output.resolve()}",
                        f"-DVERSION={version}", f"-DPUBLISH={publish.resolve()}", f"-DWEBVIEW={bootstrapper.resolve()}",
                        f"-DREMOVE_LIST={remove}", SCRIPT], check=True)
        verify(output, files, Path(temp) / "extracted")


if __name__ == "__main__":
    build(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3], Path(sys.argv[4]))
