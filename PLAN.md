# Plan: telemetry study of the open balance questions

Decisions:
- Use only real play sessions on the main slot (not autotest, not test slots). Two co-op runs (2026-11-12/13 and 2026-11-14/15) carry most of the data; three short solo sessions carry the only time use data.
- Older runs have no time use (spec 1760). Use proxies from damage, repair and build money events, and say so.
- One report addition in tools/telemetry: building after fights (question 4), so the next playtest answers it directly.

Steps:
1. Pull telemetry, list real sessions.
2. Analysis per sector and per mission (stays, missions, heat clock, fights, Strike outcomes, co-op money).
3. Report table: building after fights, with a unit test.
4. Study doc docs/telemetry-study.md; chart for the PR.
5. Patch BALANCE.md open questions 2 and 3 in place, link the study.
6. Delete PLAN.md.
