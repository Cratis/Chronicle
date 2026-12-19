<!-- cratis-ai-managed: skills/cratis-platform-configure-environment/references/elixir.md -->
# Bind an Elixir host to its Chronicle environment

## Contents

- Prerequisites
- Configuration keys
- Supply and guard the binding
- Choose the namespace
- Prove store and namespace
- Inspect, diagnose and render safely
- Not supported in this SDK

Module, variable and store names such as `MyApp`, `CHRONICLE_EVENT_STORE`, `warehouse` and `fixture-probe` are illustrative.

## Prerequisites

- The `cratis_chronicle` package in `deps` in `mix.exs`, and `cratis_arc` as well when Arc hosts the application.
- `Cratis.Chronicle.Client` started in the application's supervision tree. The client is the only place the binding is set.

## Configuration keys

The SDK reads no environment variables and binds no configuration section. The application reads its own environment, usually in `config/runtime.exs`, and passes the values as client options.

| Client option | Selects | When the key is absent |
| --- | --- | --- |
| `:connection_string` | The kernel: a `chronicle://` or `chronicle+srv://` string, or a parsed `ConnectionString` struct | `chronicle://localhost:35000` without credentials, silently |
| `:event_store` | The event store | `"default"` (lowercase) |
| `:namespace` | The namespace for every call that does not pass its own | `"Default"` |
| `:name` | The client's registered name, when the application runs several clients | `Cratis.Chronicle.Client` |
| `:server_address` | A bare `"host:port"`, used only when `:connection_string` is absent | not used |
| `:skip_tls_validation`, `:load_balancer` | Override the connection string's `skipTlsValidation` and `loadBalancer` | the connection string's values |

Gotchas:

- Defaults apply only to an **absent** key. `connection_string: nil`, which `System.get_env/1` returns for an unset variable, also falls back to the local kernel without any warning. `event_store: nil` and `namespace: nil` are passed through as `nil`, not replaced by a default.
- A value must start with its scheme. `localhost:35000` fails to parse. A host without a port uses `35000`.
- A malformed string raises `ArgumentError` while the client starts, so the whole application fails to start.
- A value without credentials sends no authentication at all. This includes the fallback for an absent key. Unlike other SDKs, this client does not sign in with the development credentials on its own. For a local kernel that requires authentication, use `ConnectionString.development/0`. For a local kernel without authentication, `?auth=none` states the intent explicitly.
- The client starts and returns before it reaches the kernel. Calls made before the channel exists return `{:error, :not_connected}`.

## Supply and guard the binding

The deployment's secret provider sets the variables. `config/runtime.exs` only maps them:

```elixir
import Config

config :my_app, :chronicle,
  connection_string: System.get_env("CHRONICLE_CONNECTION_STRING"),
  event_store: System.get_env("CHRONICLE_EVENT_STORE"),
  allow_development_connection: config_env() == :dev
```

The application refuses a missing or unexpected binding before the client starts:

```elixir
defmodule MyApp.Application do
  use Application

  @impl true
  def start(_type, _args) do
    binding = Application.fetch_env!(:my_app, :chronicle)

    children = [
      {Cratis.Chronicle.Client,
       connection_string: MyApp.ChronicleBinding.connection_string!(binding),
       event_store: MyApp.ChronicleBinding.event_store!(binding),
       otp_app: :my_app}
    ]

    Supervisor.start_link(children, strategy: :one_for_one, name: MyApp.Supervisor)
  end
end

defmodule MyApp.ChronicleBinding do
  alias Cratis.Chronicle.Connections.ConnectionString

  def event_store!(binding) do
    case binding[:event_store] do
      name when is_binary(name) and name != "" -> name
      _ -> raise "Missing Chronicle event store"
    end
  end

  def connection_string!(binding) do
    case binding[:connection_string] do
      value when value in [nil, ""] ->
        if binding[:allow_development_connection],
          do: ConnectionString.development(),
          else: raise("Missing Chronicle connection string")

      value ->
        value |> parse!() |> require_allowed!(binding[:allowed_server])
    end
  end

  defp parse!(value) do
    ConnectionString.parse(value)
  rescue
    ArgumentError -> raise "Invalid Chronicle connection string"
  end

  # Set allowed_server to {host, port} only where exactly one server is allowed.
  defp require_allowed!(parsed, nil), do: parsed

  defp require_allowed!(%ConnectionString{scheme: "chronicle", server_addresses: [only]} = parsed, {host, port}) do
    if {only.host, only.port} == {host, port},
      do: parsed,
      else: raise("Chronicle connection string names a server that is not allowed")
  end

  defp require_allowed!(_parsed, _allowed),
    do: raise("Chronicle connection string must name exactly one server")
end
```

- The messages are fixed. The parser's `ArgumentError` is discarded because its message can quote parts of the value.
- Passing the parsed struct instead of the string means `inspect` of the client's start options hides the password and API key (see Inspect, diagnose and render safely).
- The development value applies only when `config_env()` is `:dev`. Every other environment fails at start with `Missing Chronicle connection string`.
- Observable result: an unset variable stops `mix phx.server`, `mix run` or the release at boot with the fixed message. Recovery: set the variable in the secret provider and restart. Never copy the value into `config/*.exs`.

## Choose the namespace

The Chronicle SDK has no namespace resolver. The namespace is the client's `:namespace`, or the `namespace:` option of an individual call. That option is accepted by appends, event log reads, read model queries and the other per-call functions.

- **Single tenant**: leave `:namespace` unset (`"Default"`) or set it once on the client.
- **One host per tenant**: set `:namespace` on the client from the environment, like the event store.
- **Background work for a known tenant** (jobs, start-up tasks, admin tools): pass `namespace: "contoso"` on each call.
- **Per request without Arc**: derive the namespace in your request pipeline from the authenticated principal, never from a header the caller controls, and pass it as `namespace:` on every call. Decide explicitly what an anonymous caller gets.
- **Per request with Arc**: configure Arc tenancy and pass `ctx.chronicle` to every Chronicle call. Arc commands that return `{:append, event}` already use it.

```elixir
defmodule MyApp.Arc do
  use Cratis.Arc.Application, otp_app: :my_app, tenancy: [resolver: :claim]
end

defmodule MyApp.Inventory.Listing.StockLevels do
  use Cratis.Arc.ReadModel, model: MyApp.Inventory.StockLevel

  query :all_stock_levels, many: true do
    Cratis.Chronicle.all(MyApp.Inventory.StockLevel, ctx.chronicle)
  end
end
```

How Arc maps its tenant to the namespace (details in `cratis-arc-isolate-tenant`):

- A named tenant becomes `namespace:` in `ctx.chronicle`.
- The default tenant (`nil`, empty, `Default` or `[NotSet]`, in any case) adds nothing, so calls use the client's `:namespace`. Use `Cratis.Arc.Tenancy.default?/1` to detect it.
- An explicit `namespace:` in Arc's `chronicle:` option wins and pins every request to that one namespace.
- Resolvers: `:header` is the default and reads `x-cratis-tenant-id` (or `tenant_header`). `:query` reads `tenantId`. `:claim` reads `tenant_id` (`claim_type`). `:subdomain` needs `base_domain` and falls back to the header. `:fixed` and `:development` return `tenant_id`. A custom module implements `Cratis.Arc.Tenancy`.
- `:fixed` and `:development` default to the tenant `development`, so every call lands in the namespace `development`, not `Default`.

Reactors, reducers and seeders always run in the client's own `:namespace`. A per-call or per-request namespace does not move them. A tenant whose events they must process needs a client of its own, with its own `:name` and `:namespace`.

## Prove store and namespace

Seed the event source `fixture-probe` with a `MyApp.Diagnostics.FixtureSeeded` event, in this environment only. Then run the check through the application's own client, with the options its calls really use:

```elixir
defmodule MyApp.Diagnostics.FixtureSeeded do
  use Cratis.Chronicle.Events.EventType, id: "fixture-seeded"
  schema do
    field :label, :string
  end
end

defmodule MyApp.BindingCheck do
  alias Cratis.Chronicle.Client
  alias Cratis.Chronicle.EventSequences.EventLog

  # chronicle: the options the application's calls use, for example ctx.chronicle under Arc.
  def run(expected_store, expected_namespace, chronicle \\ []) do
    client = Keyword.get(chronicle, :client, Client)

    with :ok <- Client.await_registration(client),
         config = Client.config(client),
         namespace = Keyword.get(chronicle, :namespace, config.namespace),
         :ok <- expect(config.event_store == expected_store, :wrong_event_store),
         :ok <- expect(namespace == expected_namespace, :wrong_namespace),
         {:ok, [_ | _]} <-
           EventLog.get_for_event_source(
             "fixture-probe",
             Keyword.merge(chronicle, event_types: [MyApp.Diagnostics.FixtureSeeded])
           ) do
      :ok
    else
      {:ok, []} -> {:error, :fixture_missing}
      {:error, _} = error -> error
    end
  end

  defp expect(true, _reason), do: :ok
  defp expect(false, reason), do: {:error, reason}
end
```

- The namespace is resolved the way the SDK resolves it: the call's `namespace:` if present, otherwise the client's `:namespace`.
- In a running release, `bin/my_app rpc 'IO.inspect(MyApp.BindingCheck.run("warehouse", "Default"))'` runs the check inside the live node, through its client. For another tenant, pass that tenant's options, for example `[namespace: "contoso"]`. To prove an Arc resolver, call the check from a request that carries the tenant's real signal, with `ctx.chronicle`.
- Observable result: `:ok`. `{:error, :wrong_event_store}`, `{:error, :wrong_namespace}` or `{:error, :fixture_missing}` means the host is bound elsewhere. `{:error, :timeout}` or `{:error, {:failed, status}}` means it never registered.
- Recovery: fix the variable or the tenant signal and restart. Do not seed, reset or replay the store to make the check pass.

## Inspect, diagnose and render safely

- `Cratis.Chronicle.Client.config(client).event_store` and `.namespace` return the resolved store and the client's namespace. Before the client has started, `config/1` raises.
- `Cratis.Chronicle.has_events_for?("fixture-probe", opts)` returns `{:ok, boolean}`. It is a cheaper presence check than the typed read, but it does not prove which event is there.
- `EventLog.get_for_event_source(id, opts)` reads an event source's events. Use `event_types:` to require the known event, and `decode: true` to get `AppendedEvent` structs instead of raw wire events.
- `Cratis.Chronicle.EventStores.get_all(opts)` lists the stores. `get_namespaces(opts)` lists the namespaces of the client's store, or of `event_store:`. Every client creates its store and namespace when it connects, so a misspelt name shows up as an extra entry rather than as a missing one.
- `ConnectionString.parse/1` returns a struct without connecting. It has `scheme` (`"chronicle"` or `"chronicle+srv"`) and `server_addresses` (a list of structs with `host` and `port`). `server_address/1` returns only the first address, so do not use it for the single-host check. `authentication_mode/1` returns `:client_credentials`, `:api_key` or `:none`; use it to refuse an unauthenticated binding in production.
- `ConnectionString.development/0` is `localhost:35000` with the kernel's development client credentials. `ConnectionString.default/0` is `localhost:35000` without credentials. Use both for local work only.
- Development TLS allowance: `skipTlsValidation` is `true` unless set, so the client accepts the development kernel's self-signed certificate. On a non-local host, the client logs a start-up warning about it. Set `skipTlsValidation=false` or `skip_tls_validation: false` for every real server. `insecure_remote?/1` tells whether a parsed value triggers the warning.
- Readiness: `Client.await_registration/2` returns `:ok`, `{:error, :timeout}` or `{:error, {:failed, status}}`. `Client.registration_status/1` reports `:pending`, `:registering`, `:registered` or `:failed`. Neither checks the namespace or any data.
- Credential safety: `inspect/1` of a `ConnectionString` hides the password, the API key, the certificate password and the raw query parameters. It still shows the client id and the hosts. `ConnectionString.format/1`, `to_string/1` and string interpolation return the full value, credentials included. Never log those, a raw `System.get_env/1` value or a parser message.

## Not supported in this SDK

- **Configuration binding and environment variables**: read the environment in `config/runtime.exs` and pass client options.
- **Named connection fallback** (an orchestrator-injected connection): map the orchestrator's variable to your own config key in `config/runtime.exs`.
- **Derived event store name**: always set `:event_store`. Otherwise the client silently uses `"default"`.
- **Header, subdomain, claim and custom namespace resolvers**: pass `namespace:` per call from the authenticated principal, or use Arc tenancy.
- **Event store per call**: the store is fixed per client. Start another client with its own `:name` and pass `client:` on calls.
- **Default namespace constant**: use the literal `"Default"`.
- **Header trust warning**: nothing warns that Arc's default `:header` resolver trusts whatever the caller sends. Choose `:claim`, or strip the header at the ingress.
- **Development-fallback warning**: refuse the missing binding at start-up (see Supply and guard the binding).
- **Event store start-up log**: log `Client.config(client).event_store` and `.namespace` yourself after start. They hold no secret.
- **Health check**: combine `await_registration/2` with the fixture read in a readiness endpoint, behind authentication.
- **Rendering without the client id**: build the text from `server_addresses` yourself.
