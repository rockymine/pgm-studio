---
paths:
  - "src/PgmStudio.Client/**"
  - "src/PgmStudio.Api/Program.cs"
  - "tests/e2e/**"
  - "tests/js/**"
---

# The client

- `Pages/` holds standalone routable pages. `Features/<Tool>/` holds one tool's host with its phases, steps and
  inspectors. `Components/` is shared by every tool and is one flat namespace. A body used by two tools moves there.
- `*Phase` names a whole phase and `*Step` one step of it.
- `js/studio/geometry/symmetry.js` is the preview twin of `PgmStudio.Geom.Fold`. Change both together, and add no
  third copy.
- Every script in `js/studio/geometry/` is held to the C# answer by `tests/fixtures/browser-geometry`. A new export
  gets a case there, or its reason in the `unasked` list of the JS test where C# has no answer. `WRITE_BROWSER_GEOMETRY=1` writes the answers: run `BrowserGeometryTests` first, then the JS test.
- Serve the client without `app.MapStaticAssets()`: it stops the hosted WebAssembly from booting. See
  `docs/client/routing-and-ia.md`.
- A browser library is one pinned file under `wwwroot/js/studio/vendor/`, with the command that regenerates it in its
  header. Fetch it with `npm pack`, and load nothing from a CDN. A vendored subset logs a console error for a missing
  name.
- Components and their use: `docs/client/ui-conventions.md`. Screen text: `docs/client/writing-for-the-ui.md`.
