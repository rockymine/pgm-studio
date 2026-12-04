# The component vocabulary

The studio's Blazor UI is built from a shared set of components rather than copy-pasted class markup. This is
the reference for which component to reach for, what each one takes, and the handful of rules that keep Blazor
and the CSS from fighting each other. Where a component lives is `CLAUDE.md`'s Client folder rule
(`Pages/`, `Features/<Tool>/`, `Components/`); this is what is *in* `Components/`.

How the copy on a panel is worded is `writing-for-the-ui.md`.

Read alongside:
- `../../src/PgmStudio.Client/wwwroot/css/studio/tokens.css` — the custom properties. A component never
  hardcodes a colour, a space or a radius; it emits classes that resolve to tokens.
- `../../src/PgmStudio.Client/wwwroot/css/studio/components/` — one stylesheet per shared component
  (`buttons.css`, `form-fields.css`, `canvas-dock.css`, …). `components.css` beside it is only the list of
  imports, in cascade order: `icons.css` first, because a context rule such as `.thing svg` has the
  specificity of `svg.lucide` and only source order decides between them. A new component gets its own file
  and a line in that list; restyling a component means opening its file.
- `canvas-interaction.md` — the canvas primitive palette, a separate visual system for things drawn on a
  canvas rather than laid out in the DOM.
- The `/design` page (`Pages/Design.razor`) is the living style guide, and it renders the **real** components
  rather than hand-written examples, so the showcase cannot drift from production. It is the visual-regression
  oracle for any change here. It shows the `tokens.css` colours, type scale, typefaces, spacing, radii, shadows and icon sizes as
  swatches that follow the theme toggle, then the components grouped by role — primitives, forms, data and lists,
  layout and navigation, the filter rail, editor chrome, feedback and problems, and the entry surfaces. Its own
  contents rail is a `FilterSidebar` of `FilterPanel`s. A component that gains a parameter or a variant gains its
  example there in the same change; markup written by hand on that page is only markup no component owns (the
  region tree, the cards, the meter).

## Why components at all, given global CSS

The studio styles by **global class names**, not scoped `.razor.css`, and that is load-bearing rather than
incidental: JavaScript reaches elements by class, the theme system swaps tokens under those classes, and
`/design` documents them. What it costs is that the markup using a class is pure structure with no logic — so
it gets copy-pasted, and a page that needs a modifier reaches for an inline `style` because no component
carries one.

The failure that argues for the vocabulary already happened once: `/generator` grew a parallel set
(`gen-field`, `gen-chip`, `gen-grid`) re-implementing `field`, `filter-chip` and `card-grid`. Adopting a component is a **zero-visual-diff** refactor — it emits the same
classes the markup did — which is what makes it reversible per file and checkable against `/design`.

## The vocabulary

By tier, each grounded in the classes it emits.

**Primitives** — leaf, style-only. `Button` (`action-btn` plus its `--primary`/`--danger`/`--warn`/`--icon`
variants, `Size="lg"` (the 44px entry-point button), an optional lucide `Icon` name, an `Href` that switches it to an `<a>`, and `Writes`/`Deletes`/`Builds`, which
close it where the caller may not, below), `WriteGate` (the same answer for a control that is not a
`Button`), `Badge`, `Chip`
(`filter-chip`, with an optional `Count` that appends how many items the option would show), `HelpMark` (the hover explainer a `Section` can carry), `Toast`, `Icon`, and `PlayerHead` —
a person's initial on a neutral tile, with the front of an account's head over it as the studio serves it at
`/api/minecraft/player/{uuid}/head` — eight pixels drawn large, the face with the hat over it the way the game
draws it — so a browser asks no third party and a head the studio cannot get leaves the initial showing.
`StudioMark` is the studio's mark, the favicon's block outlined in the theme's strongest text colour, which the
studio bar and an editor's bar both lead with. A `Button`'s `primary` variant is drawn in ink (`--primary-bg`, the
strongest text colour as the fill and the page as the label), so the one action a surface leads with reads first
without spending the accent that selection and focus use.

**Forms** — `Field` is the atom the whole system is built from: it owns the label, the required mark, the unit,
the `?` and its help or glossary term, the note under the control and the error line, and the input itself is
`ChildContent`; `docs/client/writing-for-the-ui.md` says what each of those holds. Three controls carry every number and
every pick from a list. `NumberField` is the number box: it clamps what is typed to its `Min`/`Max` and snaps
the box back to the clamped value, a null `Value` is a blank box, and `OnCleared` answers a box emptied where
blank means "none". `RangeField` is the slider: `ValueChanged` follows the thumb and `OnCommit` fires once on
release, so a live preview binds the first, a save or a reload the second, and a readout that moves while the
work waits binds both — the readout itself is the `Field`'s `LabelEnd`. `Select` is the dropdown, taking its
rows as `SelectOption` values — a value, the word it is offered under, the note it carries on hover and the
heading it sits under — so grouping and labelling are decided once rather than at each site that offers a
list; `Slim` is the narrower panel-row box and `Canvas` the floating control of the canvas chrome. `CoordField`
is the labelled coordinate cell; `SwatchRow` is the control a **colour** is chosen with, generic in what a swatch stands for — a block's data
value in the library, a colour word in Configure — because a set of sixteen colours is picked by clicking the
colour and a dropdown of their names makes the author read what they can already see; and
`FilterGroup` is one facet of a filter rail (below); `PictureCard` is a picture over a name — the figure a link or a button, then the name, a right-aligned meta and whatever body the page adds — and the library, the shape catalog and the generator all draw their cards with it; `AuthorsEditor` is the shared author/contributor block every tool's Identity step uses — each row's mark
is an initial over a hue hashed from the row's own uuid or name, so a page carrying authors fetches nothing
from outside the studio to draw them.

**No raw `<input type="number">`, `<input type="range">`, `<input type="search">` or `<select>` stands outside
`Components/`.** A number, a slider, a search box and a dropdown go through `NumberField`, `RangeField`,
`SearchField` (the search glyph inside the field, its placeholder naming what is searched) and `Select`, so
restyling every one of them is an edit to those components and their stylesheets (`form-fields.css`,
`search-field.css`, `range-field.css`, and
`canvas-chrome.css` for the canvas dropdown) rather than a hunt through the tools. A site that needs something
a component does not offer — an event, an id, a class — gets a parameter on the component, not raw markup
beside it.

**Data** — `Section` (`panel-section` plus its header, description, help, actions and footer), `SectionHeader`
on its own, `BoardKey` (the four inks a page of server-drawn boards is read by, in the page's own `--board-*` tokens, drawn once beside
them), `ListRow` (the list row with its swatch, label, tag, go-arrow and a `Trailing` slot for a control
the row carries), `DetailHeader` (an inspector head: icon, label, trailing badges), and `FilterPanel`
(one titled block of a filter rail, below).

**Layout** — the shells. `StudioShell` is the page skeleton (`editor-page` + the two bars + body + footer), and
`Focused` makes it an editor's page: no studio bar and no footer, the studio's menu opened from the `EditorBar`
instead, with whether that menu is open held by the shell and cascaded to the bar as `StudioMenu`;
`AppNav` is the studio's own bar on every other page — the `StudioMark` and name (home), the links Maps, Generator, Library, Rules and Glossary, and at the right a search that opens the command palette — the commands, and the maps, glossary terms and rules it finds — icon buttons for the keyboard shortcuts and the design reference, `TextSizeMenu`, the theme and
`AccountMenu`, who is signed in, whose menu holds Tokens, and Users and API docs for an admin; a visitor is shown `SignInButton`, the Discord sign-in, alone and with no menu — the one sign-in the studio draws, which an editor's bar carries in its place. Its links and its four tools sit in one panel, which is the bar's own row on a wide window, a menu sliding in from the left below 960px, and the only form it takes on a focused page, where it carries the search and the account too; in the menu each tool is a row naming itself, and a touch screen is offered no keyboard shortcuts; `Topbar` is a page's bar under it where the page has something to put there — a `Crumbs` trail composed from `Crumb`, a *View
only* tag on a read-only page seen by someone signed in (a visitor's sign-in in `AppNav` already says why), and the page's actions — and a page whose only crumb would be its own name draws none, its heading being that name; the shell draws a bare `Topbar` for such a page only to tell someone signed in that it opens read-only. A `Button` marked `OmitClosed` is not drawn where its action is closed; `EditorBar` is the one bar the editors draw instead (the `StudioMark` that opens the studio's menu, the crumb
*Maps / the map's name /* and a `ProgressSwitch` between the map's tools, then for a visitor the `SignInButton` (the studio menu then carries no account), else the *View only* tag, `State`, `History` (Undo and Redo,
not drawn on a read-only page), `Commands`, a divider and Back/Next; Back, `History` and Next are its foot, which joins the row
on a wide window and is pinned to the window's bottom on a narrow one; it names no phase, which is the rail's; the page's rail reaches it as `StudioRail`, which a phone's sheet
draws in the rail's place, unfolded; `NoMove` drops Back/Next, and `LabelledCommands` spaces text buttons wider than icon-only ones); `AppFooter` closes every page but an editor's with a brand caption and the repository; `NavRail` and `NavButton` are the
left rail, each button its glyph over its name, since a rail of glyphs alone leaves the reader to remember which is which — and an editor's (`FoldKey`) is its chapter list: each phase a row with its glyph and name, the open one in the accent with its `Steps` under it on a thread of dots, a `Foot` for what is not a phase, folding by a round control on its edge to the glyphs and the open phase's dots with each name on hover, remembered per tool; `Workspace`, `Sidebar`, `Inspector` (one width everywhere, 420 px, which its handle drags between 260 and 680, so no phase widens or narrows it) and `ContentColumn` are the four content shells every tool
arranges itself from, and `FilterSidebar` is the `Sidebar` of a page that narrows a list or jumps between sections of one page (the `/design` contents rail), which on a narrow window folds behind a button naming it (`Title`, *Filters* unless the page says otherwise); `PageHeading` is the one heading a browse or admin page opens on; `LandingHero` is the studio entry's opening block, mounted by `Index` and shown on `/design`, and `MapThumb` the 16:9 picture box of a map (the in-game picture over a placeholder that stays where none can be drawn); `SideDrawer` (a title, optional `HeaderActions` icon buttons beside the close button, a scrolling body and an optional footer; `Wide` for a picture rather than a form)
finishes the set.

**Canvas** — the floating chrome over a `WorldCanvas`: `CanvasReadout` (read-only but for its zoom, which fits the board on a press where the host passes its fit), `CanvasOverlayBar` with `OverlayChip`,
`CanvasDock` with `DockGroup`, `DockButton`, `DockModeButton`, `DockChoice` (one option of a set the dock
picks between, where `DockModeButton` flips a two-state mode) and `DockFlyoutGroup`, plus `CanvasRoundButton`
and `ViewModeToggle`. `IsoView` holds a host's 3-D preview state and `IsoToggle` renders the 2D/3D switch with
the note that says why it is disabled, so the plan and the sketch share one.

**Terrain** — the material vocabulary shared by the Sketch tool's Decoration phase and the library:
`MaterialEditor`, `BlockPicker`, `SlotSelect` (filling a slot with one block or a saved pattern — one list
offering nothing, *A single block* or the patterns grouped by kind, the block picker under it once a block is
chosen, and the bound pattern's own picture beside the control) and `HouseViews`.

**Checks** — how a finding is shown wherever a tool lists them. `ProblemList` takes `Problem`s — a `Finding` with
what it is to the author (`Problem`, `OutOfRange`, `LeftOut`, `Warning`) — and draws one collapsible row per rule,
grouped worst first: a severity glyph, the rule id as a link to `/rules?rule=ID` in a new tab, and the rule's
first sentence, wrapped in full rather than cut to one line, since a rule is read by its whole title. An open row says what to do (the rule's `fix`, read through the shared `RuleBook`) and lists
every place it fired; a term out of range shows its value against its band. Opening a row lights all its places
and pressing one lights that one, which the host hears through `OnLight` and draws however it draws. A finding's
kind is the caller's to set: `Problem.Of(finding)` reads its severity, and `Problem.Of(violation)` reads a plan
violation's `kind`, which is what tells a value out of range from a problem. `RuleWords` holds the words the client
puts on a rule — the action names, the family names in pipeline order, the term labels.

**Editor** — feature components that are not vocabulary but have more than one consumer: `SmartSuggestion`,
which the Configure tool and the design showcase both mount. The world canvas and the bodies drawn beside it —
`WorldCanvas`, `RegionTree`, `SliceView`, `BuildHeightSideview` — are the Configure tool's alone and live in
`Features/Configure/`.

## A page that may not write

**Whether a page may write is the shell's to decide, and the panels' to show.** `StudioShell` asks
`StudioAccess.ReadOnlyReasonAsync` about the address it is on — a page under `/maps/{slug}/` edits that map and
asks `GET /api/map/{slug}/access`; the map list, the catalogue, the design page and the whitelist page write
nothing; every other page needs someone on the whitelist — and where the answer is no it hands the reason to
the tool's bar as `StudioReadOnlyReason`, which shows *View only* with the reason on hover, and cascades
`StudioReadOnly` to everything beneath it. No tool states its own read-only-ness, so a new tool is read-only for a visitor the
moment it sits in the shell.

Three shells answer the cascade. `Inspector` and `ContentColumn` put their content in a disabled `<fieldset>`,
which is the browser's own way of greying every input, select and button inside it at once; the library
editor does the same over its name, fields and save. `DockGroup` is authoring unless it is marked `Viewing`,
and an authoring group is not drawn on a read-only page — so select and pan stay, and every tool that draws
goes.

**An action that writes is marked as one, and closes where the caller may not write.** A `Button` marked
`Writes` (a save, a *New*, an import, a build, a remove) reads the shell's `StudioWriteReason` cascade: where it
is set the button is disabled and the reason is its tooltip, and a `Button` with an `Href` is drawn without
its `href` and with `aria-disabled`, so a *New* that opens an editor goes nowhere. The reason is
`StudioAccess.WriteReasonAsync`: on a page that writes it is the page's own read-only reason, and on a page
that writes nothing, such as the map list, it is whether the caller may write at all, since an action there
starts something on a page that does. Until the shell has asked, every such action is closed.

**Deleting a shared row is an admin's, and `Deletes` says so.** A library entry is shared by everyone, so a
`DELETE` of one is refused to anyone but an admin; a `Button` marked `Deletes` reads `StudioDeleteReason` and
closes the same way. A control that is not a `Button` (the theme strip's add) reads the same two answers through `WriteGate`, and an `EditorBar` whose Next
writes takes `NextWrites`. Reading is never marked, so it stays open to a visitor.

**A sidebar is greyed a control at a time, because it holds what is picked as well as what is changed.** A
`Section` marked `Writes` (a sketch layer's name and base, the plan's reference trace, Configure's build height,
team size and symmetry centre) puts its content in a disabled fieldset with the reason on hover. A `SwatchRow`
marked `Writes` (adding a team or a wool) disables its swatches, and a `ListRow` marked `Writes` (a suggested
core to confirm, the map's symmetry to choose) goes inert. The rows that only pick stay live.

**A canvas is told whether it may change anything, and refuses at the source.** A component inside the shell
reads `StudioWriteReason` and hands it to its canvas's `setReadOnly` (`WorldCanvas`, `SliceView`, the build
height side view); a tool that renders the shell reads it through a `WriteGate`'s `OnChanged`. Read-only, a
canvas pans, zooms, selects and measures, and begins no draw, drag, handle, placement, paint or chord that
would change the document; the sketch marks nothing dirty, so nothing is saved or discarded
(`canvas-interaction.md` §3).

**Downloading a map builds it, so it is closed to a visitor too.** A map's export is made on request — the
world written, the ZIP packed — and the server gives it the `member` policy (`docs/access.md`). A `Button`
marked `Builds` (the sketch's *Download*, the plan's world ZIP, Configure's export, where an `EditorBar`
takes `NextBuilds`) reads `StudioBuildReason`, which is `StudioAccess.BuildReasonAsync`: open to anyone on the
whitelist whichever map the page is on, and closed with the reason to anyone else. The sketch's *Download* is also
marked `OmitClosed`, so where it is closed the editor bar draws nothing in its place, as it draws no Undo or Redo on
a read-only page: a row of controls a visitor cannot use only takes the room the canvas needs.

The server refuses every write the caller may not make whatever the page shows (`docs/access.md`); this is
what lets the page say so before an edit rather than after it.

## A filter looks like a filter

**Every page that narrows a list builds its rail from three components, and the page keeps only the logic.**
`FilterSidebar` is the left `Sidebar`, ruled off from the content; below 960px it sits above the content, folded
behind its button, so the list is what the page opens on. Inside it, a `FilterPanel` is one titled
block — the heading, and a **Clear** in the heading's right slot that appears while `Active` is true and
`OnClear` is bound — and inside that, a `FilterGroup` is one facet: a `Field` label over a row of `Chip`s.
`Maps` (`/maps`), the shape catalog (`/catalog`) and the generator (`/generator`) all stand on them, so what
a facet looks like, where its count sits and where its reset sits is decided once. What each page filters by,
and what a click does, stays in the page.

**A facet is a row of chips, never a select or a list of checkboxes.** `FilterGroup Multi` marks a set the
reader can tick several of: the row gets `filter-group-options--multi`, which draws a checkbox in each chip,
ticked when the chip is on, and moves the chip's count to its right edge. A group where exactly one option
holds (a progress, a symmetry) leaves `Multi` off and carries no box. `Match` is how the ticked chips combine, read beside the label
(*has all*, *any of*); `End` is a control at the label row's right edge, such as an author group's
*Select all*, styled `filter-group-action`.

**A count belongs to the chip.** `Chip Count="n"` renders `filter-chip-n`; a page that counts nothing leaves it
unset. What the counts mean, where a reader needs it, is the panel's `Section Description`.

**A block that only holds settings is a `FilterPanel` with no `OnClear`.** The generator's *Layout settings*
(size band, symmetry, wools) sits above its *Shape filters* panel in the same rail, so both read
as one rail while only the second offers *Clear*. Panels are titled for what they do — *Filters*, *Shape
filters*, *Layout settings* — and every change applies at once: there is no Apply button to
forget.

## Typefaces

**Geist carries every word; Geist Mono carries what is read as data.** `tokens.css` names the two stacks,
`--font-sans` and `--font-mono`, and nothing else names a family: the page body, a label, a heading and a sentence
take the sans, and a slug, a coordinate, a block id, a count and the `map.xml` preview take the mono, because those
are copied or compared down a column. Both are the variable woff2 files of Geist 1.3.1, vendored under
`wwwroot/fonts/geist/` with their SIL Open Font License and declared in `css/studio/fonts.css`, whose header holds the
command that regenerates them; the sans is preloaded by `index.html`, so a page is not set twice. Text drawn on a
canvas or written into an svg attribute cannot read a custom property, so it asks `fontStack()` in
`js/studio/shared/ui-scale.js`, which reads the token from the page.

## Text size

**Every size in the client is one design size times `--ui-scale`.** Type, icons, the control height, the
spacing steps and the two panel widths in `tokens.css` are each `calc(<px> * var(--ui-scale))`, and the
reader picks the scale from `TextSizeMenu` in the studio bar: *Small* 0.9, *Normal* 1, *Large* 1.15 and
*Larger* 1.3, kept in `localStorage` as `pgm-text-size` and applied by the inline script in `index.html`
before any stylesheet loads. A rule that writes a raw pixel size escapes the setting, so a new size is a
token or a `calc` over the scale. Text drawn on a canvas is outside every stylesheet and takes its size from
`labelPx` in `js/studio/shared/ui-scale.js`, which reads the same scale.

The default type scale is 15 / 14 / 13 / 12 / 11px, and a button is at least 28px tall at the default size,
above the 24 × 24px minimum target size of WCAG 2.2 (2.5.8).

## A narrow window

**The studio is laid out for a desktop and stays usable down to a phone.** Every rule below is in the stylesheet
of the thing it changes, and `tests/e2e/narrow-windows.mjs` holds the result: at 390 and 768px no page lets an
element run past the window's edge unless it sits in a box that scrolls sideways.

| Width | What changes |
|---|---|
| ≤ 1180px | The studio bar's search folds to its glyph (`app-nav.css`). |
| ≤ 959px | The studio bar's links and tools become its menu, and the bar is pinned to the window's top (`app-nav.css`). The page scrolls as one document rather than in columns, and a workspace wraps — a filter rail first and folded, then the canvas or the list at the full width, then the side panels, two abreast where they fit (`editor.css`, `filter-sidebar.css`); a library entry stacks its preview, its outline and its fields, each at the full width (`library.css`). An editor's bar is one row pinned to the window's top — the mark, the path, the state or the *View only* tag, the commands — and its foot is pinned to the bottom: Back, Undo and Redo, Next. The canvas fills the window between them, and the rail, open or folded, is a column held beside the page as it scrolls (`editor-bar.css`, `editor.css`). |
| ≤ 860px | The maps table reads each map as a short block (`map-table.css`). |
| ≤ 640px | The studio bar drops the studio's name beside its mark. |
| ≤ 599px | An editor draws no rail: the middle of its foot is a button naming the phase and step, which opens a sheet drawing the rail, unfolded. Its crumb drops *Maps* and stacks the map's name over the tool, and Back keeps only its arrow. Any other page lays its rail across the top, each button at its own width, and a rail wider than the window scrolls across rather than squeezing its names (`editor-bar.css`, `editor.css`). |
| a touch screen | A control is 44px tall, the target size of WCAG 2.5.5 (`--control-height`, `pointer: coarse`). |

## How a row of things lines up

**A single-line field is the control height, and so is every control in a row with one.** An icon button beside
one is that height wherever the row is built — `buttons.css` sizes it from the row, so no row restates it. `.field-input` that is
not a `<textarea>` is `--control-height` tall, so a search box beside a `Select`, or a name beside a role and
an **Add**, meet on one line; a row that mixes them gives its children that height rather than letting each
size itself from its own padding. A composer is the other way up: the text box takes the full width and the
buttons sit in a footer under it, what the thing can be closed as on the left and **Send** on the right, so a
tall box never leaves a short button hanging beside it.

**Fields sit in sections, short ones two to a row.** An inspector's body is `Section`s, so fields are one gap
apart (`--space-3`) and sections a larger one (`--space-6`); a field placed straight in the inspector's column takes
the section gap and reads as a section of its own. Short fields — a number, a short select, a two-chip state — go
in a `field-grid` and say so with `Half`, two to a row; a field that needs the width spans both, and a short one
with no partner takes the row — short fields pair within each run between full-width ones, so a full-width field
in the middle of a grid does not shift the pairs after it. A name is never short: it takes the width. Controls in
a row meet on one line whatever their labels carry, and a label too long for its column breaks after its name,
keeping its unit and `?` together. A thing's on/off is its eye — in its list row and in its inspector's header — never a
second control in the form.

**One thing, one control.** A seed is `SeedField` everywhere: the number and *Reroll*, under *Seed*. What an
inspector shows is deleted by `InspectorDelete`, the full-width danger button pinned to the inspector's foot —
never an icon in the header beside the close, so Delete is found where it was last time. A row in a sidebar list
is its glyph and name first, then the tools that act on it in place — earlier, later, the eye that switches it —
on the right, shown on hover or when picked and taking no room while hidden, so a name has the whole row; a row
switched off keeps its eye in view. The glyph is the thing's kind, named in its tooltip, so a row never spends
width on a tag repeating it. The tools are one component, `StackRowTools` in a `.stack-row`: the modifier list
and the paint-rule list draw earlier, later and the eye; Sketch's layer list draws the eye alone, since a layer's
place in the stack is its base y, and its eye changes only what is drawn, so it is open to a visitor.

**A `?` means there is an explanation the label and its unit do not give.** It sits after the label, a gap from
it on the label's centre line, and only there. Which texts earn one, and every other channel a text can go in,
is `docs/client/writing-for-the-ui.md`.

**A list row's name is the part that keeps its width.** Where a row carries a name and facts about it — a
badge, a time, a coordinate — the name takes the first line and the facts go on a second line under it
(`list-row--two-line`, `list-row__text`, `list-row__meta`), so the name is never what is cut short to make room
for them. A name that can still be cut carries itself as its `title`. A table does the same across columns:
a name and a slug each stay on one line and are cut, and below a wide screen the table drops columns rather
than scrolling sideways.

**A page opens on its name.** The crumb in the page's bar navigates and is too small to say where the reader is,
so every browse and admin page — Maps, the generator, the shape catalog, the library and each of its kinds,
Users, Tokens — opens on one `PageHeading`: the crumb's word at `--font-xl`, a line saying what the page is for,
and the page's own actions on the right. A tool that works on a canvas does not: its editor bar names the map and the phase,
and the canvas wants the height.

**Every page's bar is one height.** `.topbar` and `.editor-bar` are each at least a control and its padding
tall whether the bar carries a button or only the crumbs, so moving between pages never moves the content under it.

**An icon-only action says it is busy by its glyph.** A `Button` of variant `icon` has no label to swap for
`BusyLabel`, so a running one stays disabled, keeps its glyph and pulses it (`.action-btn--busy`), and the caller
changes its `Title` to say what it is doing. The sketch's *Download* is the one.

**A status is a word before it is a colour.** A check's result is a `Badge` in the meaning variant that fits
it. A list whose every row has a state — a note's thread — says the state as a muted word instead, because five
statuses in three hues make every row ask for attention. Any colour that is drawn comes from the tokens: one
written straight into a component's stylesheet does not follow the theme, and reads as a pastel patch in the
dark one.

**Keyboard focus is one ring.** `:focus-visible` draws a 2px accent outline outside the element everywhere,
and a text field, which holds focus however it was reached, rings itself in the accent instead. A rule never
removes the outline to make focus look like hover.

**A description and a readout look different because a reader skims one and reads the other.** A `Section
Description` reads as panel body text in the secondary colour; a `Readout` — a count, a height, a score the panel
computed — reads in the bright one (`docs/client/writing-for-the-ui.md`).

## The words a form writes, and where they are declared

A Razor markup lambda cannot contain a string literal, so every wire word an inspector writes has to be a
constant somewhere. Where that somewhere is decides whether the form and the reader can drift apart.

**A kind is declared in `PgmStudio.Vocabulary` and taken from there by everyone who spells it.** `ShapeKinds`
(rectangle, circle, polygon, lasso, polyline, and the solids box, wedge, cylinder, sphere, torus, arch, which `geometry/shape.js` draws as the footprint `ShapeKinds.Footprint` names), and `PropKinds` (stroke, fluid, flora, tree, boulder, house, chest, cloud, schematic) are the two the client writes. `Client` reaches `Vocabulary`
through `Contracts`, so the picker takes the same constant the reader does: `PlacedProp`'s
`[JsonDerivedType]` attributes name `PropKinds`, and the sketch gate judges against `ShapeKinds.All`.
There is one list, not two that agree.
The sketch's Layout dock spells its pieces the same way: every kind it places is a `PlayPieceKinds` constant
declared there, and the dock adds only the label and the swatch each is drawn in.

**A field name stays the client's.** `PropFields`, `MarkFields`, `SpecFields`, `PushFields`, `ReliefFields`
and `GrainFields` name the JSON keys a form writes into a document the client holds as a `JsonObject`. They
have one consumer and are that consumer's constants, which is the rule `WordSet` states: a word set with only
one party spelling it is not vocabulary.

**What a shared constant cannot check is whether a word still has a reader**, and that is what
`KindVocabularyTests` is for: every prop kind must name a derived type and answer the pass's order question,
and every shape kind must rasterize to ground. Adding a word to a set
without teaching a reader fails there rather than in a board that quietly lost a shape.

## What a panel says

Every text a screen shows — a label, a unit, a `?`, a note, a readout, a tooltip, a placeholder, a section's
title and description, an empty state, an option — has one channel, one mechanism and one form, and
`docs/client/writing-for-the-ui.md` is where they are written down; `ClientTextTests` holds the client to it. What stays
here is what a panel does rather than what it says.

**The word an option writes is the word the document uses.** `Hold` is what
`relief_scope` and `docs/tools/sketch.md` both call it, so what an author picks can be
grepped for in `docs/` and cited in a finding. A label invented for the picker — *"yes — its ground is the
group's ground"* — is a third vocabulary for a thing that already had one, and it is the reason a reader
cannot look up what they just chose.

**Undo restores the document; every phase reading a part of it has to be told.** A history step is the whole
`getState()` value and a restore is `load()`, so the document comes back correct whichever phase is up — and
only the Draw phase *shows* it, because `load` puts the shapes back on the canvas and the restore re-announces
the shape selection. The marks and the props are rebuilt by the same call and then never
announced, so their panels go on listing what the step undid and the server-drawn overlays go on showing the
surface it was solved for. A restore therefore fires what each phase's own edits fire — `OnDressing`,
`OnRelief`, the relief and paint refreshes, with `OnThemes` announced by the `load` it is made of — and drops
the meshed board, which is a picture of a document no longer open. Rebuilding a document also clears its selection, so the mark and the prop are taken
back where the step left them standing, the way the shape already was.

**A control looks like a control, and a two-state one names both states.** A checkbox hidden behind a line of
text styled like a readout is a control nobody presses: it sits in a column of readouts, in the readouts' own
class, saying only the state it is already in. Two `Chip`s say it instead — the current state marked, the other
one visibly available — which is pressable, keyboard-reachable, and shows what the alternative is before it is
chosen.

## The API rules

**Param-first, with a slot escape hatch.** A component takes typed params for the common case and a
`RenderFragment` for the rest. `Section` is the model — `Title`, `Variant`, `Description`, `Required` and the
`Actions` right slot cover almost every use, and a `Header` slot replaces the whole title cluster when a page
needs something bespoke:

```razor
<Section Title="Spawns" Description="@desc">
  <Actions><Button Variant="primary" OnClick="Add">Add</Button></Actions>
  <ChildContent>…</ChildContent>
  <Footer>…</Footer>
</Section>
```

`Variant` is the header context — `ruled` for a right-panel inspector section, `list` for a left-panel list
header, `plain` for neither — and both of the first two are canonical rather than one being a special case.

**A control running its own action is disabled and says so, and `Button` owns both halves.** `Busy` is the
one state the button holds rather than reports: it disables the control and swaps `BusyLabel` in for the icon
and the child content, because the verb a button offers and the verb it is performing are different words —
*Save* becomes *Saving…*, *Export* becomes *Exporting…*. Pairing them in the primitive is what stops a call
site doing one without the other, and each half alone is its own fault: undisabled, a second click fires the
action twice; unlabelled, the control sits inert with no sign the first click landed. `EditorBar` forwards the
pair as `NextBusy`/`NextBusyLabel`, since the last step's Next is a verb rather than a move.

**`Busy` is held by the component that runs the action.** A flag set by a parent reaches the button only when
the parent renders, and a parent whose action was handed down as a plain delegate does not render until the
action returns — so the button stays live and unlabelled for exactly the time it should be neither. The notes
column's Send is the case: the column owns its sending state, and the phase it calls only answers whether the
note landed.

**A disabled button looks off, not lighter.** `:disabled` drops the variant's colour along with its strength and
takes no hover, since a faded primary is still a tinted fill with an accent edge and reads as a lighter button
that can be pressed. A busy button is disabled too but working, so `action-btn--busy` keeps its colour.

The swap is **keyed on `Busy`**, which is what lets a busy button carry an icon at all. It is *An icon cannot
change in place* below, applied to the one control that changes its own content: keyed, the whole button is
replaced rather than walked, so the `<i>` lucide has already detached goes with its parent instead of being
removed on its own.

**A label states what the control can do now, not what its subject is.** Where a button's word is read off one
fact and its enabled-ness off another, the two contradict each other the moment they disagree — a label naming
the map's next build over a control disabled by a compile that was refused. So the label follows whatever
disables it: the plan drawer's footer reads *Compile first* or *Fix 2 problems first*, and the map's
own word only in the state where the button can act.

**A named slot forces the others to be named too.** Blazor stops treating loose markup as `ChildContent` the
moment a component call uses one named `RenderFragment`, so a `Section` that carries `Actions` must wrap its
body in an explicit `<ChildContent>`.

**`Field` owns the label, never the input.** The input is a slot, so a field can hold anything — a raw
text `<input class="field-input">`, a `NumberField`, a `RangeField`, a `Select`, a pair of coordinate cells:

```razor
<Field Label="Map name" Required Error="@nameError" For="map-name">
  <input id="map-name" class="field-input" value="@name" @onchange="OnName" />
</Field>
```

**Modifiers are params, not inline styles.** A width, a `margin-left:auto`, a max-width — each is a modifier
class the component should carry (`Fill`, `Full`, `Class="action-btn--push-end"`), not an inline `style`, so a
redesign restyles the client from its stylesheets and tokens alone. A spacing modifier is named for what it
does to the block it sits on: `--separated` sets it apart from the block above (`panel-list--separated`,
`ctrl-row--separated`).

**The one inline style is a runtime value, passed as a custom property a class reads.** A team's colour, a
confidence, a pin's position or a column's width is data rather than design, so the markup hands it over as
`style="--swatch: @hex"` and the class decides what to paint with it: `--swatch` fills a colour swatch
(`list-swatch`, `block-swatch`, `biome-swatch`, `canvas-dock-swatch`, `badge--team`, …), `--icon-tint` colours a `geo-type-icon`,
`--meter-level` sizes a `meter-fill`. A component that takes such a value takes it as a param (`DockButton`'s
`Swatch`, `DetailHeader`'s `IconTint`, `ContentColumn`'s `MaxWidth`) and sets the property itself. A `url()` in
a custom property resolves against the stylesheet that reads it, so one carries an absolute address.

**Pass-through is deliberate where it exists.** `Section` captures unmatched values so `style`, `id` and a
`@key` reach the rendered element; `Icon` does the same for a class or a title. `@key` itself is a native
Blazor directive and needs no capture — but a component that does not capture unmatched values will refuse an
`id` outright, which is the usual cause of a mixed-content attribute error: build the value as a single
`@(...)` expression rather than mixing literal text and a Razor expression in one attribute.

**An icon cannot change in place.** `lucide.createIcons` replaces each `<i data-lucide>` with an `<svg>`, so
Blazor patching that node corrupts the reconciler. Any icon-bearing element whose glyph can change must be
`@key`ed by the glyph name, and the key belongs on the **containing element** — the button, the row — not on
the `<i>`, which lucide has already replaced. `Icon` carries that discipline in one place; it is built and
**not yet adopted**, with 156 raw `<i data-lucide>` still standing across the client.

**A glyph Lucide has no name for is the studio's own, and is named `terrain-*`.** Which icon stands for which thing today, and the move to the studio's own glyphs, is `docs/client/icon-map.md`. `icons/terrain-icons.js`
registers the terrain profiles and plans (`terrain-hill`, `terrain-river`, …) into the vendored set after
`vendor/lucide-icons.js` loads, in Lucide's node format, so `<i data-lucide="terrain-hill">` renders and fails loudly
like any other name. The vendored file is generated and never edited; `tools/vendor-icons.mjs` leaves the custom
script out of its scan, and the script reports a name Lucide later defines rather than replacing it.

## What stays raw, and why

Adoption is near-total for the atoms — two raw `action-btn`s and two raw `list-row`s remain, each a genuine
exception (a `<label class="action-btn">` wrapping an `InputFile`, and a header-embedded field). Four things
stay raw by decision rather than by backlog:

**The `sidebar-handle` bars**, in 26 files. `panel-resize.js` finds each panel by DOM sibling, so wrapping the
handle would break the resize without breaking the render — the worst kind of regression.

**The `ctrl-row` coordinate triples.** They vary too much to be one component (XYZ, XZ, radius-and-height), so
`CoordField` is the atom and the row stays markup.

**The `ds-*` set** in `design.css` — the `/design` gallery's own frame (headings, token swatches, example frames). It is
page-only by design; the examples *inside* it render production components.

**The `gen-*` set** in `/generator` is the one piece of real drift left, and it is the largest thing here: the
filter rail, the card grid, the tray and the census tables are around
forty classes backed by `generator.css`, re-implementing `workspace-sidebar`, `card-grid`, `badge` and
`filter-chip` under their own names. The atoms inside them have been picked up where they fit; the layout has
not. It is drift rather than a decision, and it is the next thing to fold in.
