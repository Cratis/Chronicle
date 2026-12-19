<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/elixir-screens.md -->
# Build LiveView screens for an Elixir module

## Contents

- One concern, one file
- Pages, dialogs and components
- Lists
- Stories
- Rules

Read this when adding a page, a dialog, a list or a reusable component as Phoenix LiveView (no generated TypeScript client). Binding the pipeline (queries, forms, identity, gates) is in `cratis-arc-invoke-command` (where installed; `references/elixir-liveview.md`). Names below are illustrative.

## One concern, one file

| Concern | File |
| --- | --- |
| State and events | `<name>.ex`: a LiveView, LiveComponent or function component named for its module, no `_live` suffix |
| Markup | `<name>.html.heex` beside the `.ex`, always; no inline `~H` |
| Styles | `<name>.css`, only for a component whose structure Tailwind classes in the markup would repeat |
| Browser code | `<name>.ts`, only what the server cannot do (local storage, downloads, focus); hooks are registered once |
| Story | `<name>.story.exs`, for every component, dialog, drawer and page |
| Specs | `for_<name>/` beside it |

- `page.html.heex` beside `page.ex` needs no wiring: Phoenix finds a LiveView's or LiveComponent's template by the underscored module name. A function component embeds its template with `embed_templates("name.html", suffix: "_html")` and `def name(assigns), do: name_html(assigns)`. Keep `.html` in the name: it is the template's format, and the embed pattern and the generators expect it.
- List the `.heex` files in `.formatter.exs` with `plugins: [Phoenix.LiveView.HTMLFormatter]` so markup is formatted like code.

## Pages, dialogs and components

- **A page** is a LiveView in the slice folder of the view that feeds it (`Permits.Listing.Page` beside the read model). It observes the view's query (`assign_observable`, or `stream_observable` for a long list), so another user's change shows without a reload, and it holds no business rule: it shows read models, runs commands and shows a refusal's messages.
- **A dialog or drawer** a slice owns is a LiveComponent in that slice (`Issuing.IssuePermitDialog`). It owns its form. The page gives it what it cannot know (`arc={arc_assigns(assigns)}`, so the command runs as the caller) and the dialog tells the page how it ended with a message (`send(self(), {:permit_issued, id})`, handled in the page's `handle_info`). The page opens it from a route (`live_action == :new`), so the URL says what is open.
- **A reusable component** lives in `components/<component>/`, one folder each, module `Parking.Components.<Name>`. Render it in a spec (`render_component/2`) and drive its events; it needs no Chronicle. A shared building block more than one module needs belongs in the shared app.
- Run commands and queries as the caller (`use Cratis.Arc.LiveView, principal: {Module, :function}`), never as the system. Declare what an audience may use once with `gate/2` on the page rather than checking in each handler.
- A read model keeps facts, not words: turn an event id, a status or a time into text where the page reads it, so it can be translated.
- Name hooks, pushed events and CSS classes with the module prefix (`parking-data-table`, `ParkingDataTable`) so two modules in one portal never clash. The portal's stylesheet must `@import` the module's `components.css` and `@source` its `lib/`.

## Lists

A list that must scroll, sort, search, pick columns and export is one reusable LiveComponent (a `DataTable`): the page gives it rows and describes columns (`:col` slots) and filters (plain maps with a `match` function); it keeps the chosen filters, columns and sort in local storage, one entry per table `id`. Build it once and reuse it; do not copy a table into a page.

## Stories

- A story is `<name>.story.exs` beside the `.ex` and `.html.heex` it shows (`use PhoenixStorybook.Story, :component` or `:live_component`). It is a script, so a release never contains it.
- Sample data comes from one module in `dev/`, shaped like what the page reads; a page story calls `Page.render/1` with it, a dialog gets a stub `arc`.
- A page or component that contains a table with a fixed id cannot show two variations at once: give each state its own story file.
- A spec fails when a template has no story beside it, so the rule holds.

## Rules

- Every LiveView of a module adds one `on_mount` hook that swallows the portal's generic events, or a click on empty space crashes it.
- Mount a module's pages in the host's router behind the permission it needs, and only when the module is on (a compile-time flag), so a host without the module has neither route nor assets.
- Done when each page, dialog and component has a story, a spec drives its events, and no `.ex` contains markup.
