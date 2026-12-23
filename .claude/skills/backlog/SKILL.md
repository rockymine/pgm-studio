---
name: backlog
description: File, find, reword or close a task in pgm-studio's BACKLOG.md, and get the next free task id. Use when work is found that will not be done now, when a task ships or is dropped, or when a task id needs looking up.
---

# The backlog

`BACKLOG.md` holds open tasks only, grouped by the concept they share. `[ ]` is open and `[~]` is started or waiting.

## File a task

1. Get an id: `dotnet run tools/board-check.cs --next <prefix>`. The prefix names the documents the task will change.
2. Check that no rule has the id: `GET /api/rules?rule=<id>` answers empty.
3. Write about 80 words, at most 250: what to build, where it lands, any number the author stated, and one line of
   evidence with coordinates. Measure before filing.
4. Put it in the group that shares its foundation. A task that waits for a decision says which one.

| Prefix | Documents |
|---|---|
| `TS` `TC` `TE` `TG` `TH` `TL` | `docs/tools/`: sketch, configure, edit, generator, shapes, library |
| `G` | `docs/generator/` |
| `C` | `docs/client/` |
| `WE` | `docs/world-export/` |
| `WS` | `docs/world-scan/` |
| `PG` | `docs/pgm/` |
| `GP` | `docs/gameplay/` |
| `RP` | the documents at the root of `docs/`, and anything else |

Older prefixes stay on the entries that carry them. An id is never changed or reused.

## Close a task

Delete the entry and name its id in the commit message, also when the task was dropped. Git is the record of what
shipped. Then search `docs/` for the id and correct every sentence that still calls the work open.

## Look one up

- `dotnet run tools/board-check.cs --has <id>` says whether it is open, or which commits name it.
- `dotnet run tools/board-check.cs --dangling` lists ids in `docs/` that nothing explains.
- `dotnet run tools/board-check.cs --gate --against origin/main` fails when an id is open twice, or when main has given an
  id this branch files to another task. CI runs it. Fetch main and run it again right before a merge.
