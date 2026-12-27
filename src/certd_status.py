"""PortBook adapter for CertD 1.48.0. Run via SSH stdin only."""
import datetime
import json
import sqlite3
import sys

from pathlib import Path

TZ = datetime.timezone.utc


def stamp(ms):
    return datetime.datetime.fromtimestamp(ms / 1000, TZ).strftime("%Y-%m-%d %H:%M:%S")


def report(db, domain):
    db.execute("pragma query_only=on")
    db.execute("begin")
    rows = db.execute("""
        select c.expires_time, c.status, c.disabled, c.revoke_time, p.id, p.disabled,
               json_extract(p.content,'$.triggers[0].props.cron')
        from cd_cert_info c left join pi_pipeline p on p.id=c.pipeline_id
        where c.domain=?
        order by (c.status='active' and coalesce(c.disabled,0)=0 and coalesce(c.revoke_time,0)=0) desc,
                 c.expires_time desc limit 2
    """, (domain,)).fetchall()
    def current(row):
        return row[1] == "active" and not row[2] and not row[3]

    if not rows or (len(rows) > 1 and (not current(rows[0]) or current(rows[1]))):
        return {"error": "ambiguous"}
    expires, state, disabled, revoked, pipeline, off, cron = rows[0]
    if not expires:
        return {"error": "missing"}
    output = dict(domain=domain, expires=stamp(expires),
                  state="revoked" if revoked else "disabled" if disabled else state,
                  schedule=cron if not off else "disabled", fetched=stamp(datetime.datetime.now(TZ).timestamp()*1000))
    task = db.execute("""
        select id,status,json_extract(pipeline,'$.status.startTime'),
          json_extract(pipeline,'$.stages[0].tasks[0].steps[0].type'),
          json_extract(pipeline,'$.stages[0].tasks[0].steps[0].status.status'),
          json_extract(pipeline,'$.stages[1].tasks[0].steps[0].type'),
          json_extract(pipeline,'$.stages[1].tasks[0].steps[0].status.status')
        from pi_history where pipeline_id=? order by id desc limit 1
    """, (pipeline,)).fetchone()
    if task:
        ident, status, start, apply_type, applied, deploy_type, deployed = task
        output.update(task=status, started=stamp(start) if start else None)
        if status != "skip":
            if apply_type == "CertApply":
                output["apply"] = applied
            if deploy_type == "1PanelDeployToWebsitePlugin":
                output["deploy"] = deployed
    return output


if __name__ == "__main__":
    try:
        dbfile = Path(CONFIG["db"])
        if not dbfile.is_absolute() or not dbfile.is_file():
            raise ValueError("Invalid database location")
        with sqlite3.connect(dbfile.as_uri()+"?mode=ro", uri=True, timeout=3) as connection:
            print(json.dumps(report(connection, CONFIG["domain"]), ensure_ascii=True))
    except (sqlite3.Error, ValueError, TypeError, OSError, OverflowError):
        sys.exit(1)
