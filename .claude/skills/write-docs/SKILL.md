---
name: write-docs
description: Write or restructure a document under pgm-studio's docs/. Says which folder a subject belongs in, what a document leaves to the API and the code, and how the writing is checked. Use before adding a document or rewriting a section.
---

# Write a document

## Where it goes

A folder is named for a subject, so a new page joins the document that already owns its subject where there is one.

| Folder | Holds |
|---|---|
| `tools/` | one document per studio tool, with `flow.md` first |
| `generator/` | layout generation: `model.md` governs, `vocabulary.md` has one row per type, `rules-history.md` is frozen |
| `world-export/` | what the export writes into a world |
| `world-scan/` | what the studio reads out of a world |
| `pgm/` | the `map.xml` contract |
| `client/` | the browser half |
| `gameplay/` | how maps are played; `approaches.md` holds the author's own claims |
| root | notes on the whole repository |

## What it holds

- Write from the code. Where the code and an older document disagree, the code is right.
- Leave out what the API serves: routes, fields, failure codes, rules and glossary words.
- A tool document covers what the tool is, what it writes, what that compiles to, its steps in working order, driving it
  over HTTP, and its limits.
- Describe what exists. Something unbuilt carries its task id.
- Run every JSON example against the studio before committing it.
- Prose makes the claim and a table supports it.
- Keep corpus measurements: nothing else can produce them again.

## Check it

`dotnet run --project tools/PgmStudio.CodeCheck -- check writing <file>` reports every fault by line, and `rules` prints
the budgets. `preserved <before> <after>` names any word a restructuring lost.
