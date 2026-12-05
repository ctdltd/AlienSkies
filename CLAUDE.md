# Notes for Claude sessions

Start with [docs/HANDOFF.md](docs/HANDOFF.md): the release routine, which machine does what, current status and open items. Then [README.md](README.md) and [docs/DESIGN.md](docs/DESIGN.md).

- Android only builds on Michael's PC (Legion9i), through Remote Control. CI and cloud sessions build everything else (`AlienSkies.CI.slnf`).
- Release numbers are `YYddd.hhmm`; never hand-set `1.0.0`.
- Never read or commit anything from the signing folders. Play Store uploads need Michael's typed go-ahead in the thread.
- Check drawing changes with `tools/AlienSkies.Preview` (renders a PNG on any OS).
- When you ship a release or close an open item, update *Current status* and *Open items* in docs/HANDOFF.md.
