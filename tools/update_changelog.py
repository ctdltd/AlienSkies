#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-or-later
"""Add a release to the Changelog section at the bottom of README.md.

Each release in the changelog carries a hidden marker naming the commit it was built from:

    <!-- release: 26333.2027 ref: 9c4bacd21e6330ebddeec3929d08c591bfe9a882 -->

A new entry lists what reached that release since the newest marked one: every pull request
merged into the history (by its title, which GitHub puts in the merge commit) plus any commit
made straight to the branch. Running it again for a release that is already listed does nothing.

    python tools/update_changelog.py --version 26334.0915            # release HEAD
    python tools/update_changelog.py --version 26334.0915 --ref origin/release/26334.0915
    python tools/update_changelog.py --version 26334.0915 --dry-run  # print the entry only
    python tools/update_changelog.py --check                         # validate the markers

The Changelog workflow (.github/workflows/changelog.yml) runs this whenever a release/<version>
branch or v<version> tag is pushed, so the release scripts only need to push that branch.
"""
from __future__ import annotations

import argparse
import datetime as dt
import re
import subprocess
import sys
from pathlib import Path

REPO_URL = "https://github.com/ctdltd/AlienSkies"
ENTRIES_MARKER = "<!-- changelog:entries -->"
RELEASE_MARKER = re.compile(r"<!-- release: (?P<version>\S+) ref: (?P<ref>[0-9a-f]{7,40}) -->")
VERSION = re.compile(r"^(?P<yy>\d{2})(?P<ddd>\d{3})\.(?P<hhmm>\d{4})$")
PR_MERGE = re.compile(r"^Merge pull request #(?P<num>\d+) from (?P<branch>\S+)")
# Merges that only bring a branch up to date, and this tool's own commits, are not changes.
SKIP_SUBJECT = re.compile(r"^(Merge (branch|remote-tracking branch|origin/|main)|Changelog: )")


def git(*args: str) -> str:
    return subprocess.run(["git", *args], check=True, capture_output=True, text=True).stdout


def release_date(version: str) -> str:
    """26333.2027 -> '29 Nov 2026' (YYddd.hhmm: two-digit year, day of the year, local time)."""
    m = VERSION.match(version)
    if not m:
        raise SystemExit(f"error: version {version!r} is not YYddd.hhmm (e.g. 26333.2027)")
    day = dt.date(2000 + int(m["yy"]), 1, 1) + dt.timedelta(days=int(m["ddd"]) - 1)
    return f"{day.day} {day:%b %Y}"


def changes(since: str, until: str) -> list[str]:
    """Bullet lines for each change on the first-parent history in since..until, newest first."""
    log = git("log", "--first-parent", "--format=%H%x1f%s%x1f%b%x1e", f"{since}..{until}")
    items = []
    for record in filter(None, (r.strip() for r in log.split("\x1e"))):
        _sha, subject, body = (record.split("\x1f") + ["", ""])[:3]
        pr = PR_MERGE.match(subject)
        if pr:
            title = next((line.strip() for line in body.splitlines() if line.strip()), pr["branch"])
            items.append(f"- {title} ([#{pr['num']}]({REPO_URL}/pull/{pr['num']}))")
        elif not SKIP_SUBJECT.match(subject):
            items.append(f"- {subject}")
    return items


def build_entry(version: str, sha: str, previous: str | None, items: list[str]) -> str:
    if not items:
        items = [f"- No source changes since {previous}; rebuilt and re-released."]
    lines = [f"<!-- release: {version} ref: {sha} -->", f"### {version} ({release_date(version)})", "", *items]
    return "\n".join(lines) + "\n"


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--version", help="the new release number, YYddd.hhmm")
    ap.add_argument("--ref", default="HEAD", help="commit, branch or tag the release was built from (default HEAD)")
    ap.add_argument("--readme", default=str(Path(__file__).resolve().parent.parent / "README.md"))
    ap.add_argument("--dry-run", action="store_true", help="print the entry instead of writing README.md")
    ap.add_argument("--check", action="store_true", help="only check that the changelog markers are well formed")
    args = ap.parse_args()

    readme = Path(args.readme)
    text = readme.read_text(encoding="utf-8")
    if text.count(ENTRIES_MARKER) != 1:
        raise SystemExit(f"error: {readme} needs exactly one '{ENTRIES_MARKER}' line in its Changelog section")
    head, entries = text.split(ENTRIES_MARKER, 1)
    released = [(m["version"], m["ref"]) for m in RELEASE_MARKER.finditer(entries)]
    for version, _ in released:
        release_date(version)

    if args.check:
        print(f"ok: {len(released)} releases listed, newest {released[0][0] if released else 'none'}")
        return 0
    if not args.version:
        ap.error("--version is required (or use --check)")
    if any(v == args.version for v, _ in released):
        print(f"{args.version} is already in the changelog; nothing to do")
        return 0

    sha = git("rev-parse", "--verify", f"{args.ref}^{{commit}}").strip()
    previous, since = released[0] if released else (None, None)
    items = changes(since, sha) if since else changes(git("rev-list", "--max-parents=0", sha).split()[0], sha)
    entry = build_entry(args.version, sha, previous, items)

    if args.dry_run:
        print(entry, end="")
        return 0
    rest = entries.lstrip("\n")
    readme.write_text(head + ENTRIES_MARKER + "\n\n" + entry + ("\n" + rest if rest else ""),
                      encoding="utf-8", newline="\n")
    print(f"Added {args.version} to {readme} ({len(items)} changes since {previous or 'the first commit'})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
