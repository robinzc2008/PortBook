import sqlite3
import sys
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))
from docker_sites import match, routes
from certd_status import report
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
from check_release import issues, without_version


class ReleaseChecks(unittest.TestCase):
    def test_version_only_in_metadata(self):
        version = ".".join(["1", "0", "0", "0"])
        metadata = f'[assembly:AssemblyVersion("{version}")]'
        cleaned = without_version(metadata, "src/Settings.cs", version)
        self.assertFalse(list(issues(cleaned)))
        for source in ("src/Settings.cs", "executable", "README.md"):
            data = without_version(metadata + " host=" + version, source, version)
            self.assertIn("unexpected IPv4", issues(data))

    def test_wrong_version_blocked(self):
        version = ".".join(["1", "0", "0", "0"])
        metadata = f'<assemblyIdentity name="PortBook.Community" version="{version}"/>'
        self.assertIn("unexpected IPv4", issues(without_version(metadata, "src/app.manifest", "other")))


class Adapters(unittest.TestCase):
    def test_domains_and_subpaths(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            (root / "conf.d").mkdir()
            proxy = root / "sites" / "app" / "proxy"
            proxy.mkdir(parents=True)
            (root / "conf.d" / "app.conf").write_text(
                "server {\n listen 443 ssl;\n server_name docs.eu.example.net;\n"
                " include /www/sites/app/proxy/*.conf;\n}\n")
            (proxy / "app.conf").write_text(
                "location ^~ / {\n proxy_pass http://127.0.0.1:8000;\n}\n"
                "location /assets {\n proxy_pass http://localhost:8001;\n}\n")
            items = [("app", "web", "running", "bridge", "127.0.0.1:8000->80/tcp"),
                     ("static", "web", "running", "bridge", "0.0.0.0:8001->80/tcp")]
            found = list(match(items, routes(root, "host.example.org"), "host.example.org"))
            self.assertEqual([x[-1] for x in found], ["docs.eu.example.net", "-"])
            self.assertEqual(next(match(items, [], "host.example.org"))[-1], "-")

    def test_ambiguous_domain(self):
        items = [("web", "web", "running", "bridge", "0.0.0.0:8000->80/tcp")]
        result = next(match(items, [("x.example.org", 8000), ("y.example.org", 8000)], "host.example.org"))
        self.assertEqual(result[-1], "-")

    def test_certd_selection(self):
        db = sqlite3.connect(":memory:")
        self.addCleanup(db.close)
        db.executescript("""
            create table cd_cert_info(domain,expires_time,status,disabled,revoke_time,pipeline_id);
            create table pi_pipeline(id,disabled,content);
            create table pi_history(id,status,pipeline,pipeline_id);
            insert into cd_cert_info values ('*.example.com',1800000000000,'inactive',0,0,1);
            insert into cd_cert_info values ('*.example.com',1900000000000,'active',0,0,1);
            insert into cd_cert_info values ('demo.example.org',2000000000000,'active',0,0,2);
            insert into pi_pipeline values (1,0,'{"triggers":[{"props":{"cron":"0 0 9 * * *"}}]}');
        """)
        result = report(db, "*.example.com")
        self.assertEqual(result["domain"], "*.example.com")
        self.assertEqual(result["state"], "active")
        self.assertEqual(result["schedule"], "0 0 9 * * *")
        self.assertRaises(sqlite3.OperationalError, db.execute, "delete from cd_cert_info")
        db.rollback()
        self.assertEqual(report(db, "other.example.net"), {"error": "ambiguous"})


if __name__ == "__main__":
    unittest.main()
