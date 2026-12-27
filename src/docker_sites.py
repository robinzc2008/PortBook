"""Read only Docker metadata and the 1Panel HTTPS root routes."""
import re
import subprocess
from collections import defaultdict
from pathlib import Path

DOMAIN = re.compile(r"(?=.{1,253}$)(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z][a-z0-9-]*")


def config(path, root):
    if path.is_symlink() or path.resolve().parent != root:
        raise ValueError("Unexpected site config path")
    return re.sub(r"#[^\n]*", "", path.read_text(encoding="utf-8"))


def routes(root, host):
    if not root.is_absolute():
        raise ValueError("Expected absolute path")
    folder = root / "conf.d"
    files = list(folder.glob("*.conf"))
    if not files:
        raise ValueError("Missing 1Panel sites")
    for path in files:
        text = config(path, folder)
        if not re.search(r"(?m)^\s*listen\s+(?:\S+:)?443\b", text):
            continue
        names = {n.lower() for group in re.findall(r"(?m)^\s*server_name\s+([^;]+);", text)
                 for n in group.split() if DOMAIN.fullmatch(n.lower())}
        if not names or len(re.findall(r"(?m)^\s*server\s*\{", text)) != 1:
            continue
        parts = [text]
        for site in re.findall(r"(?m)^\s*include\s+/www/sites/([\w.-]+)/proxy/\*\.conf\s*;", text):
            if site in (".", ".."):
                continue
            proxy = root / "sites" / site / "proxy"
            parts.extend(config(p, proxy) for p in proxy.glob("*.conf"))
        targets = set()
        for part in parts:
            for block in re.findall(r"(?m)^\s*location\s+(?:\^~\s+)?/\s*\{([^{}]*)\}", part):
                targets.update(re.findall(
                    r"(?m)^\s*proxy_pass\s+https?://(?:127\.0\.0\.1|localhost|" + re.escape(host) + r"):(\d+)/?\s*;", block))
        if len(targets) == 1:
            for domain in names:
                yield domain, int(next(iter(targets)))


def match(containers, sites, host):
    owners, by_host, by_name = defaultdict(set), defaultdict(set), defaultdict(set)
    for name, image, state, network, ports in containers:
        for ip, first, last in re.findall(r"(0\.0\.0\.0|127\.0\.0\.1|" + re.escape(host) + r"):(\d+)(?:-(\d+))?->[\d-]+/tcp", ports):
            for port in range(int(first), min(65535, int(last or first)) + 1):
                owners[port].add(name)
    for domain, port in sites:
        by_host[domain].add(port)
    for domain, ports in by_host.items():
        if len(ports) != 1:
            continue
        candidates = owners[next(iter(ports))]
        if len(candidates) == 1:
            name = next(iter(candidates))
            by_name[name].add(domain)
    for name, image, state, _, _ in containers:
        options = by_name[name]
        short = re.sub(r"^1panel-(.+)-[a-z0-9]{4}$", r"\1", name.lower())
        preferred = [d for d in options if d.split(".")[0] == short]
        domain = preferred[0] if len(preferred) == 1 else next(iter(options)) if len(options) == 1 else "-"
        yield name, image, state, domain


if __name__ == "__main__":
    raw = subprocess.check_output(["docker", "ps", "-a", "--format",
        "{{.Names}}|{{.Image}}|{{.State}}|{{.Networks}}|{{.Ports}}"], text=True, timeout=8)
    items = [line.split("|") for line in raw.splitlines()]
    sites = routes(Path(CONFIG["root"]), CONFIG["host"]) if CONFIG["root"] else []
    for row in match(items, sites, CONFIG["host"]):
        print(*row)
