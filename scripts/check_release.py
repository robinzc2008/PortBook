"""Check release inputs without printing the values that triggered a rule."""
import argparse
import hashlib
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
ALLOWED = re.compile(
    r"(?:\.gitignore|\.gitattributes|LICENSE|README\.md|CHANGELOG\.md|build\.ps1"
    r"|src/(?:[A-Za-z]+\.cs|Theme\.xaml|app\.manifest|docker_sites\.py|certd_status\.py)"
    r"|tests/(?:Tests\.cs|test_adapters\.py)|scripts/check_release\.py)"
)
RULES = {
    "private key": r"-----BEGIN (?:[A-Z0-9 ]+ )?PRIVATE KEY-----",
    "SSH key": r"(?:ssh-\S+|ecdsa-\S+)\s+AAAA[A-Za-z0-9+/]{18,}",
    "fingerprint": r"SHA256:[a-z0-9+/]{40,}",
    "local profile": r"(?:[a-z]:[\\/]+users|/home|/Users)[\\/]+[\w.-]+",
    "email": r"[\w.+-]+@(?:[\w-]+\.)+[a-z]{2,}",
    "token": r"(?:gh[pousr]_|github_pat_|sk-(?:proj-)?|AKIA)[a-z0-9_-]{16,}",
    "embedded auth": r"https?://[^\s/]+:[^\s/]+@",
    "secret literal": r"""\b(?:password|secret|token|api[_-]?key|passwd)\s*[:=]\s*['"][^'"\r\n]{5,}['"]""",
}
IP = re.compile(r"(?<![\w.])(?:\d{1,3}\.){3}\d{1,3}(?![\w.])")
FIXTURES = {"0.0.0.0", "127.0.0.1", "100.64.0.1"}
# https://www.gnu.org/licenses/gpl-3.0.txt (LF)
GPL3_SHA256 = "3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986"


def without_version(data, name, version):
    """Exclude only the project's exact version metadata, never a bare address."""
    if name == "src/Settings.cs":
        for key in ("AssemblyVersion", "AssemblyFileVersion"):
            data = data.replace(f'[assembly:{key}("{version}")]', "")
    if name in ("src/app.manifest", "executable"):
        data = data.replace(f'<assemblyIdentity name="PortBook.Community" version="{version}"/>', "")
    if name == "executable":
        # CLI custom attribute (prolog, length, version, zero named arguments).
        data = data.replace("\x01\0" + chr(len(version)) + version + "\0\0", "")
        for key in ("FileVersion", "ProductVersion", "Assembly Version"):
            data = re.sub(key + r"\x00{1,2}" + re.escape(version) + r"\x00", "", data)
    return data


def issues(data):
    for name, pattern in RULES.items():
        if re.search(pattern, data, re.I):
            yield name
    if any(v not in FIXTURES and not v.startswith("0.") for v in IP.findall(data)):
        yield "unexpected IPv4"


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def inputs(staged):
    if staged:
        for row in git("ls-files", "--stage", "-z").split(b"\0"):
            if row:
                meta, name = row.split(b"\t", 1)
                mode, oid, stage = meta.split()
                if mode != b"100644" or stage != b"0":
                    raise ValueError("Unexpected mode or merge conflict")
                yield name.decode(), lambda: git("cat-file", "blob", oid.decode())
    else:
        for path in ROOT.rglob("*"):
            name = path.relative_to(ROOT)
            if name.parts[0] in (".git", "dist", "release", "artifacts", "__pycache__"):
                continue
            if path.is_symlink():
                raise ValueError("Unexpected symlink")
            if path.is_file() and "__pycache__" not in name.parts:
                yield name.as_posix(), path.read_bytes


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--staged", action="store_true", help="read exact Git index blobs")
    parser.add_argument("--binary", action="store_true", help="also inspect dist/PortBook.exe")
    parser.add_argument("--preview", action="store_true", help="inspect the separate preview build with --binary")
    args = parser.parse_args()
    if args.preview and not args.binary:
        parser.error("--preview requires --binary")
    blocked = False
    license_ok = False
    count = 0
    readme = git("show", ":README.md") if args.staged else (ROOT / "README.md").read_bytes()
    match = re.match(r"# PortBook · v(\d+\.\d+\.\d+)\r?\n", readme.decode("utf-8-sig"))
    if not match:
        print("BLOCK missing release version")
        return 1
    version = match[1] + ".0"
    for name, read in inputs(args.staged):
        if not ALLOWED.fullmatch(name):
            print("BLOCK: unexpected file outside source allowlist")
            blocked = True
            continue
        raw = read()
        if name == "LICENSE":
            license_ok = hashlib.sha256(raw.replace(b"\r\n", b"\n")).hexdigest() == GPL3_SHA256
        data = raw.decode("utf-8-sig")
        count += 1
        flags = set(issues(without_version(data, name, version)))
        if name == "src/Settings.cs" and not all(
            f'[assembly:{key}("{version}")]' in data
            for key in ("AssemblyVersion", "AssemblyFileVersion")
        ):
            flags.add("assembly version mismatch")
        if name == "src/app.manifest" and f'version="{version}"' not in data:
            flags.add("manifest version mismatch")
        if name == "CHANGELOG.md" and not re.search(r"^## v" + re.escape(match[1]) + " ", data, re.M):
            flags.add("release notes missing")
        if "\x00" in data:
            flags.add("binary")
        if flags:
            print("BLOCK", name, sorted(flags))
            blocked = True
    if not license_ok:
        print("BLOCK missing or modified GPLv3 license")
        blocked = True
    if args.binary:
        output = ROOT / "dist" / ("preview" if args.preview else "")
        binary = (output / "PortBook.exe").read_bytes()
        if (f'<assemblyIdentity name="PortBook.Community" version="{version}"/>'.encode() not in binary
                or version.encode("utf-16-le") not in binary):
            print("BLOCK executable version mismatch")
            blocked = True
        for text in (binary.decode("latin1"), binary.decode("utf-16-le", "ignore"),
                     binary[1:].decode("utf-16-le", "ignore")):
            flags = set(issues(without_version(text, "executable", version)))
            if flags:
                print("BLOCK executable", sorted(flags))
                blocked = True
    if not count or blocked:
        return 1
    print("PASS", count, "index files" if args.staged else "source files",
          "+ executable" if args.binary else "")
    return 0


if __name__ == "__main__":
    sys.exit(main())
