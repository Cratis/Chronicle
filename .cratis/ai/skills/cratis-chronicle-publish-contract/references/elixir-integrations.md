<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/elixir-integrations.md -->
# Elixir: webhooks, external services and captures

## Contents

- Deliver events to an HTTP receiver (webhook)
- Register an external service the kernel may call
- Turn external data into events (capture)

These definitions tell the **kernel** to call out or poll; nothing runs in your BEAM node. Webhooks and external services belong to the client's **event store**, not a namespace. Every function takes `client: name` for a named client; a client that was never started raises `ArgumentError`, and one without a channel yet returns `{:error, :not_connected}`. Confirm the URL, credentials and authority before registering, and keep them out of logs. Names below are illustrative.

## Deliver events to an HTTP receiver (webhook)

Default: declare a module and let the client register it at start (found through `otp_app:`, or listed in `webhooks: [...]`).

```elixir
defmodule Shipping.WebHooks.BillingFeed do
  use Cratis.Chronicle.WebHooks.Webhook, id: "billing-feed", target_url: "https://billing.example.com/hooks/parcels"
  alias Cratis.Chronicle.WebHooks.DefinitionBuilder

  @impl true
  def define(builder) do
    builder
    |> DefinitionBuilder.with_event_type(Shipping.ParcelDispatched)
    |> DefinitionBuilder.with_bearer_token(System.fetch_env!("BILLING_HOOK_TOKEN"))
  end
end
```

`:target_url` is required; `:id` defaults to the module's last segment; `:event_sequence_id` defaults to the event log. Alternative without a module: `Cratis.Chronicle.WebHooks.register(id, target_url, fn builder -> ... end)`.

| `DefinitionBuilder` function | Effect |
| --- | --- |
| `with_event_type(builder, module)` | Deliver this event type. With none selected the webhook receives every event type the client registered, so select explicitly |
| `on_event_sequence(builder, id)` | Observe another sequence |
| `with_header(builder, key, value)` | Add or replace a request header |
| `with_basic_auth(builder, user, password)`, `with_bearer_token(builder, token)`, `with_oauth(builder, authority, client_id, client_secret, scope \\ nil)` | Outbound authentication. Alternatives: the last one called wins |
| `not_replayable(builder)` | The kernel does not redeliver history on replay |
| `not_active(builder)` | Register it switched off |

| `Cratis.Chronicle.WebHooks` function | Returns |
| --- | --- |
| `register(module)`, `register(id, target_url, configure)` | `:ok` or `{:error, reason}` |
| `register_discovered()` | Registers every discovered webhook module |
| `all()` | `{:ok, [%Definition{id, event_sequence_id, event_types, target, replayable?, active?}]}`; `target` is `%Target{url, headers, authorization}` and `authorization` is always `nil` on a read (credentials are never returned) |
| `remove(id)` | `:ok` or `{:error, reason}`; listing is not an instruction to remove |

## Register an external service the kernel may call

A named HTTP API or database that captures (and other kernel features) reference by name. The name is also the definition's id, so keep it stable. `register/2` returns `:ok` or `{:error, reason}`.

```elixir
alias Cratis.Chronicle.ExternalServices
alias Cratis.Chronicle.ExternalServices.DefinitionBuilder

:ok =
  ExternalServices.register("InvoicingApi", fn builder ->
    builder
    |> DefinitionBuilder.http("https://invoicing.example.com")
    |> DefinitionBuilder.with_bearer_token(token)
  end)
```

| `DefinitionBuilder` function | Effect |
| --- | --- |
| `http(builder, url)` | HTTP endpoint |
| `postgre_sql(builder, host, database, username, password, port \\ 0)`, `ms_sql(...)` (same arguments) | Database endpoint. `http`, `postgre_sql` and `ms_sql` are alternatives: the last one called wins |
| `with_basic_auth/3`, `with_bearer_token/2`, `with_oauth/4,5` | HTTP authentication, alternatives as for webhooks |
| `with_header(builder, key, value)` | HTTP header on every request |
| `with_option(builder, key, value)` | Provider-specific database connection option |

There is no client function to list or remove external services; use the Workbench.

## Turn external data into events (capture)

A capture appends events to this store from an external source. Declare one module per capture; the client saves it at start (through `otp_app:` or `captures: [...]`) and on every reconnect, skipping a capture whose declaration is unchanged. Register the external service and the appended event types before the capture: validation looks both up by name.

```elixir
defmodule Shipping.Captures.InvoiceCapture do
  use Cratis.Chronicle.Captures.Capture, name: "InvoiceCapture", start: true

  api_source("InvoicingApi", route: "/invoices", poll: "10m")
  key("id")

  append Shipping.InvoiceStatusChanged, when: "status" do
    set(:status, "$.status")
  end
end
```

| Declaration | Meaning |
| --- | --- |
| `use ... Capture, name:, id:, start:` | `name` defaults to the module's last segment; `id` defaults to a stable id derived from the module name, so a redeploy addresses the same capture; `start: true` asks the kernel to start it after saving (default `false`: saved but stopped) |
| `api_source(service_name, route:, poll:)` | Poll a registered external service |
| `events_source([EventModule, ...])` | Capture from another store's public events arriving in this store's inbox; use `key("$eventSourceId")`. Takes no poll interval, and every appended event must be a registered, non-public event type of this store, different from the source events |
| `webhook_source(path)` | Inbound webhook path. Not runnable, see the kernel limitation below |
| `key(path)` | Required. Property that identifies an item and is used to detect change |
| `append Event, when: condition do set(:field, expression) end` | Append `Event` when the condition matches. `set` targets a field of the event struct; the expression is `"$.path"` (a property of the current item; with `events_source`, of the state merged from every event for the key so far) and, with `events_source` only, `"$eventSourceId"` or `"$context.<property>"` |
| `map do ... end` | Not runnable. `rename(target, source)`, `template(target, "Hello, ${name}")`, `translate(target, source, [{"from", "to"}])`, `split(source, by: ",", into: [:a, :b])` |
| `nested :path do ... end`, `children :path, identified_by: :key do ... end` | Not runnable. Scopes holding their own `map` and `append` blocks |

`when:` conditions: `"property"` (it changed), `{:any, [...]}`, `{:all, [...]}`, `{:transition, property, from, to}`, `:added`, `:removed`, `{:expression, "..."}` (raw declaration text; not runnable). Only `:added` matches the first observation of a key; `"property"`, `:any`, `:all` and `:transition` match only changes to an item already seen.

Rules that fail at compile time: exactly one source (`MissingCaptureSourceConfiguration`); a `key` (`MissingCaptureKey`); a `when:` on every `append` (`MissingAppendCondition`); `set` on a field the event struct lacks (`TargetPropertyMustBeAProperty`); and an appended event type whose **id** does not start with a letter or contains anything but letters, digits, underscores and single hyphens between words (`ArgumentError`, for example `invoice-` or `invoice--changed`). `"InvoiceStatusChanged"` and `"invoice-status-changed"` both work (kernel 19.230.3 or later).

**Kernel limitation:** the kernel runs only `api_source` and `events_source` with root-level `append` rules. `webhook_source`, `map`, `nested`, `children`, `{:expression, ...}` conditions, and `set` expressions starting with `$` other than those listed above all compile in the module, but the kernel's validation reports each one, and a capture with any validation message does not start. The same validation reports an unknown external service, one that is not HTTP or gRPC, a missing or malformed poll interval (a number followed by `s`, `m`, `h` or `d`), and an unknown appended event type.

**Validate, then start, then confirm.** Two results hide a refusal, so do not read them as success:

- `register/1` returns `{:ok, details}` whenever the declaration parses, even if validation found problems; the capture is then saved but cannot start.
- `start/1` returns `:ok` when the kernel answered, including when it declined to start the capture because of validation messages.

Call `validate/1` and require `{:ok, []}` before starting, and after starting check that `list/0` shows the capture with `status: :started`. The same applies to `start: true`.

**Changing a started capture: stop, save, start.** The kernel refuses to save over a started capture; it does not stop it. `register/1` then returns `{:error, {:declaration_rejected, messages}}` and the running capture keeps its old declaration. This also happens on redeploy: when a discovered capture's declaration changed while it is started, the client logs a warning and retries the save every few seconds, failing each time until the capture is stopped; captures discovered after it are not registered either.

```elixir
:ok = Cratis.Chronicle.Captures.stop(Shipping.Captures.InvoiceCapture)
{:ok, _} = Cratis.Chronicle.Captures.register(Shipping.Captures.InvoiceCapture)
{:ok, []} = Cratis.Chronicle.Captures.validate(Shipping.Captures.InvoiceCapture)
:ok = Cratis.Chronicle.Captures.start(Shipping.Captures.InvoiceCapture)
```

On a redeploy, `stop/1` alone is enough: the pending retry saves the new declaration and, with `start: true`, starts it. An unchanged declaration is never re-saved, so a started capture is left running.

| `Cratis.Chronicle.Captures` function | Returns |
| --- | --- |
| `register(module)` | `{:ok, %CaptureDetails{id, name, declaration, status}}`; `status` is `:stopped` or `:started`. `{:error, {:declaration_rejected, messages}}` when the declaration does not parse or the capture is started |
| `start(module_or_id)`, `stop(module_or_id)`, `delete(module_or_id)` | `:ok` or `{:error, reason}`. `:ok` from `start` is not proof that it runs; see above |
| `list()` | `{:ok, [%CaptureDetails{}]}` |
| `validate(module_or_declaration_text)` | `{:ok, messages}` (a list of strings) from the kernel's parser and engine validation, without saving. `{:ok, []}` means runnable |
| `captured_events(capture_name, max_events: n, namespace: ns)` | `{:ok, events}`, most recent first |
| `register_discovered()` | Saves every discovered capture that is new or changed and starts those with `start: true`; stops at the first `{:error, reason}` |
