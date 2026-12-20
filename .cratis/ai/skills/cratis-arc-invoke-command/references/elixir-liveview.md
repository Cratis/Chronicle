<!-- cratis-ai-managed: skills/cratis-arc-invoke-command/references/elixir-liveview.md -->
# Bind a Phoenix LiveView to Arc

## Contents

- Default path
- Helpers
- Forms
- Stream a long or busy list
- Who is the caller
- Hide what is not available
- Verify

Use this when the screen is a LiveView instead of a generated TypeScript client. The LiveView calls the same pipeline in process: availability, authorization, validation and recording behave as they do over HTTP, with no HTTP hop, JSON or proxies. It needs `:phoenix_live_view` in the project and the Arc application (`Dispatch.Arc` below; names are illustrative) running in the supervision tree.

## Default path

```elixir
defmodule DispatchWeb.ParcelsLive do
  use Phoenix.LiveView
  use Cratis.Arc.LiveView, application: Dispatch.Arc

  alias Dispatch.Parcels.Listing.Queries
  alias Dispatch.Parcels.ReleaseParcel

  def mount(_params, _session, socket) do
    {:ok,
     socket
     |> assign_identity()
     |> assign_observable(:parcels, Queries, :pending)
     |> assign_form(:form, ReleaseParcel)}
  end

  def handle_event("validate", %{"command" => params}, socket),
    do: {:noreply, validate_form(socket, :form, params)}

  def handle_event("release", %{"command" => params}, socket) do
    case submit_form(socket, :form, params) do
      {:ok, _result, socket} -> {:noreply, put_flash(socket, :info, "Released")}
      {:error, socket} -> {:noreply, socket}
    end
  end

  def render(assigns) do
    ~H"""
    <.form for={@form} phx-change="validate" phx-submit="release">
      <.input field={@form[:parcel_id]} label="Parcel" />
      <button>Release</button>
    </.form>
    <p :for={parcel <- @parcels}>{parcel.id}</p>
    """
  end
end
```

`use Cratis.Arc.LiveView` imports the helpers and attaches the hook that applies query updates; write no `handle_info` for them. `<.input>` is the application's own core component.

## Helpers

| Helper | Behaviour |
| --- | --- |
| `assign_query(socket, key, read_model, query, args \\ %{}, opts \\ [])` | Runs the query once. Assigns the data to `key` and the full `Cratis.Arc.QueryResult` to `:<key>_result`. A failed query assigns `[]` (or `nil` when `many: false`); read the result assign for the reason. Unknown query name raises `ArgumentError`. |
| `assign_observable(...)` (same arguments) | Same, and keeps `key` current when the query's `watch:` or `topics:` fire. Before the socket connects it is a one-shot read. Calling it again for the same key replaces the subscription, which ends with the LiveView. Raises when the Arc application is not started. Whole lists are replaced. |
| `stream_observable(...)` (same arguments, plus `key:`, `dom_id:`, `insert_at:`) | Keeps a Phoenix stream current: the first emission fills it, then the browser is sent only the items added, replaced and removed, and nothing when nothing changed. Render `@streams.<key>` under `phx-update="stream"`; `:<key>_result` holds the result without its data. See Stream a long or busy list. |
| `execute(socket, command, opts \\ [])` | Runs a command struct or `{module, wire_map}` as the current caller. Returns `{:ok, result}` or `{:error, result}` with a `Cratis.Arc.CommandResult`. `validate_only: true` stops after validation. |
| `assign_form(socket, key, command, params \\ %{})` | Assigns a `Phoenix.HTML.Form` named `command` for the command module, optionally prefilled. |
| `validate_form(socket, key, params)` | Runs authorization and validation without recording anything and puts the findings on the form. Use it for `phx-change`. |
| `submit_form(socket, key, params)` | Executes. `{:ok, result, socket}` with a fresh empty form, or `{:error, socket}` with the findings on the form. |
| `assign_identity(socket, key \\ :identity)` | Assigns the `Cratis.Arc.Identity.Result` that `/.cratis/me` serves: `id`, `name`, `roles`, `details`, `authenticated?`, `authorized?`. Presentation only; operations authorize themselves. `identity(socket)` returns it without assigning. |
| `available?(socket, part, arguments \\ %{})` | Whether a command module or `{read_model, query_name}` is available to the caller: the same decision the pipeline makes first. |
| `context(socket, opts \\ [])` | The `Cratis.Arc.Context` of the current caller, for calling application code directly. |

Query `args` use the declared parameter names as atom keys. Query `opts` take `page:`, `page_size:`, `sort_by:` (wire field name) and `sort_direction:`; `assign_query` also takes `tenant:`. `execute/3` passes other options to the context (`tenant:`, `correlation_id:` and the rest of the in-process options in [the main reference](elixir.md)).

## Forms

- Form params arrive as strings under `"command"`, keyed by the snake_case field names. Arc converts them to wire names and binds them like an HTTP body.
- An empty string becomes `nil` for every field that is not `:string`. A field the form does not render is absent, so add the key as a hidden input when editing an existing item.
- A finding appears on the field its `members` name. A finding without members, an authorization refusal and an exception appear under the form's `:base` errors; render them explicitly.
- Nested inputs (`<.inputs_for>`) are not supported and raise. Flatten the command or call `execute/3` with a wire map you build.
- Required fields render the `required` attribute. Other declared rules are checked by `validate_form/3`, not in the browser.

## Stream a long or busy list

```elixir
def mount(_params, _session, socket) do
  {:ok, stream_observable(socket, :activity, Activity.Queries, :observe_activity, %{}, key: :sequence_number, insert_at: 0)}
end
```

```heex
<tbody id="activity" phx-update="stream">
  <tr :for={{dom_id, entry} <- @streams.activity} id={dom_id}>...</tr>
</tbody>
```

- Items are matched by `:key` (default: the member named `id`, in any case). Without an identity the whole list is sent again on each change.
- `insert_at: 0` puts an added item first, as the newest of a feed; `-1`, the default, appends.
- A query the caller sorts or pages is sent whole each time, because position matters. For a list the query itself reorders as data changes, use `assign_observable`.
- It names no store: a `watch:` over MongoDB or a Chronicle read model and a `topics:` notification all drive it. A query that returns one item raises.
- Done when changing one row re-sends that row only (watch the LiveView diff), and a second tab shows it. A list that blinks or reorders on every change is sorted by the caller: use `assign_observable`.

## Who is the caller

Arc reads the principal from the socket's assigns on every call, not once at mount, so a signed-out or demoted user is refused on the next call. It looks at `assigns.arc_principal` (a `Cratis.Arc.Principal`), then `assigns.current_scope.user`, then `assigns.current_user` (a map with `:id` and optional `:name` or `:email` and `:roles`); otherwise the caller is anonymous. Set that assign in an authentication `on_mount` hook that runs before the page's `mount` from a verified session, never from client params.

To resolve it another way, pass a function that takes the socket and returns a principal:

```elixir
use Cratis.Arc.LiveView, application: Dispatch.Arc, principal: {DispatchWeb.Auth, :arc_principal}
```

The tenant is the `:arc_tenant` assign, or `tenant:` on one call. When the page does not assign it, Arc resolves it with the application's tenancy resolver from the request that opened the socket (for example the `x-cratis-tenant-id` header), so add `connect_info: [:x_headers, :uri, session: ...]` to the endpoint's LiveView socket. A forwarded identity (`x-ms-client-principal*`) becomes the caller the same way, only where the application trusts forwarded identity headers. The tenant is read once, when the socket connects. Assign `:arc_tenant` from the verified session when the tenant is not a header.

A subscription is the exception: `assign_observable` captures the principal and the `:arc_tenant` assign when it subscribes, and every later update is read as that caller and tenant. `tenant:` passed to `assign_observable` affects only the first read, so set `:arc_tenant` instead. When the principal or tenant changes on a live socket, either remount (redirect, or disconnect the LiveView on sign-out), or update the verified assigns, clear the old data and call `assign_observable` again for each key; until then updates still arrive under the old identity.

## Hide what is not available

```heex
<Cratis.Arc.LiveView.Availability.available
  socket={@socket}
  version={@arc_availability}
  command={Dispatch.Parcels.ReleaseParcel}
  arguments={%{"parcelId" => @parcel.id}}
>
  <button phx-click="release">Release</button>
  <:unavailable>Releasing is not part of your plan.</:unavailable>
</Cratis.Arc.LiveView.Availability.available>
```

Pass `command={Module}` or `query={{ReadModel, :query_name}}`. Always pass `version={@arc_availability}`: a connected LiveView bumps that assign whenever audiences or suspensions change, which re-renders the component. Hiding is presentation; the server refuses regardless.

A page can declare once which events and parts depend on availability, instead of calling `available?/3` per button:

```elixir
gate "release", Dispatch.Parcels.ReleaseParcel   # after the aliases of the commands
```

The event named `"release"` is refused before `handle_event/3` runs while the command is unavailable to the caller, and `@available["release"]` holds the answer for the template (`:if={@available["release"]}`, or `disabled={not @available["release"]}`). It is recomputed when audiences change. An atom name only fills `@available`; `gate :history, level: "Parcels.History"` gates a feature or slice by path. Hiding and refusing the event are presentation: the command still decides when it runs.

## Verify

Use `Phoenix.LiveViewTest` with the Arc test case configured for the host (`configure: true`, not async; see `cratis-specifications-exercise-backend`). Render a change with an invalid value and assert the finding is shown; submit a valid form and assert the recorded effect. The in-memory test kernel has no read-model queries, so a list backed by a Chronicle read model renders empty there: assert the form, validation and recording instead.
