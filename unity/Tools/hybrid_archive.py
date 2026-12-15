"""U1.2.2 private Xcode transfer format. Standard library only, on both hosts."""
import hashlib
import json
from pathlib import Path
import re
import shutil
import stat
from zipfile import ZIP_DEFLATED, ZipFile

PIN = "6000.3.30f1"
GIB = 1024**3
MAX_COUNT = 10000
MAX_FILE = GIB // 2
MAX_TOTAL = 2 * GIB
DEPLOY = "Il2CppOutputProject/IL2CPP/build/deploy_arm64/"
TOOLS = {DEPLOY + name for name in ("il2cpp", "il2cpp-compile", "bee_backend/mac-arm64/bee_backend")}
PROJECT = "Unity-iPhone.xcodeproj/project.pbxproj"
REQUIRED = TOOLS | {
    PROJECT, "Info.plist", "Data/globalgamemanagers", "Data/level0",
    "Libraries/baselib.a", "Libraries/libiPhone-lib.a",
    "Il2CppOutputProject/Source/il2cppOutput/Il2CppCodeRegistration.cpp",
    "Il2CppOutputProject/IL2CPP/libil2cpp/il2cpp-api.h",
    DEPLOY + "libcoreclr.dylib", DEPLOY + "il2cpp.dll", DEPLOY + "il2cpp-compile.dll",
}
ROOTS = {"Classes", "Data", "Frameworks", "Il2CppOutputProject", "Libraries", "MainApp",
         "Unity-iPhone", "Unity-iPhone Tests", "Unity-iPhone.xcodeproj", "UnityFramework"}
FILES = {"Info.plist", "LaunchScreen-iPad.png", "LaunchScreen-iPad.storyboard",
         "LaunchScreen-iPhone.storyboard", "LaunchScreen-iPhoneLandscape.png",
         "LaunchScreen-iPhonePortrait.png", "process_symbols.sh", "process_symbols_il2cpp.sh",
         "validate-tbd.sh"}


def require(condition):
    if not condition:
        raise ValueError("hybrid check failed")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def validate_name(name):
    parts = name.split("/")
    require(len(name) <= 240 and (name in FILES or (len(parts) > 1 and parts[0] in ROOTS)))
    for part in parts:
        require(re.fullmatch(r"[a-zA-Z0-9_+@()-][a-zA-Z0-9_ .+@()-]*", part)
                and not part.endswith((" ", "."))
                and not part.lower().endswith((".ulf", ".alf", ".pem", ".key", ".p12", ".pfx",
                                                ".cer", ".mobileprovision", ".keychain", ".keychain-db",
                                                ".log", ".xcuserstate")))
        require(part.lower() not in ("xcuserdata", "_codesignature", "credentials"))


def manifest(commit, edit, play):
    require(re.fullmatch("[0-9a-f]{40}", commit))
    require(type(edit) is int and 15 <= edit <= 10000 and type(play) is int and 1 <= play <= 10000)
    return json.dumps(dict(commit=commit, unity=PIN, edit=edit, play=play),
                      sort_keys=True, separators=(",", ":")).encode("ascii")


def pack(root, output, provenance):
    size = 0
    count = 0
    with ZipFile(output, "x", ZIP_DEFLATED, compresslevel=3) as archive:
        archive.writestr("origin.json", provenance)
        for path in root.rglob("*"):
            item = path.lstat()
            require(not stat.S_ISLNK(item.st_mode)
                    and not getattr(item, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT)
            if path.is_dir() or path.relative_to(root).parts[0].endswith("_DoNotShip"):
                continue
            name = path.relative_to(root).as_posix()
            validate_name(name)
            count += 1
            size += item.st_size
            require(stat.S_ISREG(item.st_mode) and item.st_nlink == 1 and item.st_size <= MAX_FILE
                    and size <= MAX_TOTAL and count <= MAX_COUNT)
            archive.write(path, name)
    return size


def verify(path, expected_sha, commit, destination=None):
    """Check all entries before writing any. Extract only ordinary files to a new directory."""
    require(path.is_file() and not path.is_symlink() and 0 < path.stat().st_size <= GIB)
    require(digest(path) == expected_sha)
    with ZipFile(path) as archive:
        entries = archive.infolist()
        require(len(entries) <= MAX_COUNT + 1 and sum(e.file_size for e in entries) <= MAX_TOTAL + 1024)
        seen = set()
        for entry in entries:
            name = entry.filename
            require(name == entry.orig_filename and name.lower() not in seen and not entry.flag_bits & 1)
            seen.add(name.lower())
            require(stat.S_IFMT(entry.external_attr >> 16) in (0, stat.S_IFREG)
                    and not entry.external_attr & 0x410 and entry.file_size <= MAX_FILE)
            if name != "origin.json":
                validate_name(name)
        require(archive.getinfo("origin.json").file_size <= 1024)
        raw = archive.read("origin.json")
        data = json.loads(raw)
        require(raw == manifest(commit, data["edit"], data["play"]))
        for name in REQUIRED:
            require(archive.getinfo(name).file_size > 0)
        for name in TOOLS:
            with archive.open(name) as stream:
                # Little-endian Mach-O 64, CPU_TYPE_ARM64, executable.
                header = stream.read(16)
                require(header[:8] == bytes.fromhex("cffaedfe0c000001") and header[12:] == b"\x02\0\0\0")
        if destination is None:
            require(archive.testzip() is None)
        else:
            destination.mkdir(mode=0o700)
            for entry in entries:
                if entry.filename == "origin.json":
                    continue
                target = destination / entry.filename
                target.parent.mkdir(parents=True, exist_ok=True)
                with archive.open(entry) as source, target.open("xb") as out:
                    shutil.copyfileobj(source, out)
                target.chmod(0o700 if entry.filename in TOOLS else 0o600)
        return data
