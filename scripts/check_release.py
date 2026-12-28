"""Check release inputs without printing the values that triggered a rule."""
import argparse
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
ALLOWED = re.compile(
    r"(?:\.gitignore|\.gitattributes|README\.md|CHANGELOG\.md|build\.ps1"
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
    count = 0
    for name, read in inputs(args.staged):
        if not ALLOWED.fullmatch(name):
            print("BLOCK: unexpected file outside source allowlist")
            blocked = True
            continue
        data = read().decode("utf-8-sig")
        count += 1
        flags = set(issues(data))
        if "\x00" in data:
            flags.add("binary")
        if flags:
            print("BLOCK", name, sorted(flags))
            blocked = True
    if args.binary:
        output = ROOT / "dist" / ("preview" if args.preview else "")
        binary = (output / "PortBook.exe").read_bytes()
        for text in (binary.decode("latin1"), binary.decode("utf-16-le", "ignore"),
                     binary[1:].decode("utf-16-le", "ignore")):
            flags = set(issues(text))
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
