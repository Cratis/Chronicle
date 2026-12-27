<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/elixir-policies.md -->
# Client policies in Elixir

## Endpoint, authentication and trust

Use `:connection_string` (binary or `Cratis.Chronicle.Connections.ConnectionString` struct). `ConnectionString.default()` targets localhost:35000 without credentials; use `ConnectionString.development()` only with a matching local development kernel, because it supplies credentials. `:server_address` is a bare `"host:port"` alternative. To add a runtime secret to a parsed URI use `ConnectionString.parse(uri) |> ConnectionString.with_credentials(client_id, client_secret)` or `ConnectionString.with_api_key(connection_string, key)`; each removes the other method. Do not log the URI.

- For multiple hosts use `chronicle://node-a,node-b` (omitted ports are 35000); for DNS discovery use `chronicle+srv://cluster.example?srvNameServer=dns.example:53`. Otherwise SRV uses the system resolver. `loadBalancer=round-robin` distributes selections in turn; `random` picks randomly; the default is `least-connections`. `load_balancer: :round_robin` overrides the URI (`:least_connections` and `:random` are also accepted).
- Choose one authentication method: client ID and secret in URI userinfo for client credentials (`authPort` if token service port differs), or `apiKey` for the API-key header. Do not mix: the authentication-mode helper rejects the combination and the transport favors the key. `auth=none` suppresses both; use only on an intentionally anonymous deployment.
- TLS is on but chain validation is skipped by default. Use `skipTlsValidation=false` (or client `skip_tls_validation: false`, which takes precedence). Use `caCertificatePath` for a PEM trust bundle instead of system roots; an unreadable or invalid bundle fails setup. For mTLS supply `certificatePath` with client certificate and key, and `certificatePassword` if encrypted. `disableTls=true` is plaintext, only for an appropriate TLS-terminating proxy. A client certificate identifies the client only; it never validates the server. With one configured, put any extra server-verification settings on a `GRPC.Credential` passed as `grpc_options: [cred: credential]`; adapter-level transport options and `disableTls=true` are rejected at startup.
- `skipCompatibilityCheck=true` suppresses negotiation only when compatibility has been verified independently. `skipKeepAlive=true` skips the live session for short jobs; do not host reactors or reducers there. For services, `keepalive_timeout: 10_000` increases the default 5,000 ms stale limit; raise the kernel threshold too. `dedicated_session_channel: false` shares the data channel rather than isolating keepalives from large results.

## Registration and observation

The following are keyword options on the supervised client, not per-request settings:

- Discovery defaults on. `otp_app: :dispatch_app` scans that application's modules rather than only loaded modules. Explicit module lists merge with discovered ones, deduplicated. For a writer-only process use e.g. `discover: false, event_types: [Dispatch.ParcelReleased]`. Supply `:event_sources` for routing definitions, `:migrations` for event generation bridges, `:constraints` for standalone constraints, `:seeders` for startup seeding.
- Include `:reactors` for event handlers, `:reducers` for state folding, `:read_models` for model definitions including model-bound projections, `:projections` for standalone mappings, `:graphs` for graph models/projections, `:global_handlers` for shared variant mappings. `:read_model_reactors` must be listed explicitly. `:webhooks`, `:captures` and `:event_store_subscriptions` register outbound notifications, capture definitions and cross-store subscriptions respectively. Inspect `Cratis.Chronicle.Client.discovery_report(:dispatch)` when expected modules are missing.
- `registration: [max_attempts: 5, max_delay: 30_000, jitter: 0.2]` bounds transient registration failures. Default `initial_delay` and `max_delay` are both 5,000 ms, `multiplier` 2, `jitter` 0 (fraction 0–1), `max_attempts` `:infinity`; permanent validation errors do not benefit from retries. Transport reconnection is separate: `reconnect_base_delay: 500, reconnect_max_delay: 8_000` changes the default 1,000–10,000 ms backoff; `:retry_attempts` does not cap it.
- `drift_policy: :fail` blocks registration for warning-level event type/reactor drift or an inconclusive check, not informational reducer/projection findings. Default `:warn` reports and continues; `:ignore` skips comparison. Inspect `Cratis.Chronicle.Client.identity_drift(:dispatch)`. Each finding is `%Cratis.Chronicle.Discovery.Drift{kind, id, reason, severity}`: `:schema_changed_without_generation` (an event struct changed without a new generation: add a generation, see `cratis-chronicle-evolve-event`), `:observer_event_types_changed` (a declared observer handles other event types than the kernel recorded), `:observer_missing_from_code` (always `:info`: another client sharing the store may own it). `strict_validation: true` raises before connecting for duplicate generation or migration definitions rather than logging. Pin observer/projection IDs across renames: a derived ID follows the module path, and no warning flags a defaulted one (`mix chronicle.ids --otp-app my_app` shows which are pinned).
- `event_generation_delivery: :pinned` replaces `:compatibility` as default for reactors/reducers without their own `:generation_delivery`. `multiplex_observation: false` forces separate streams instead of sharing one when the kernel supports it. `max_concurrent_partitions: 4` reduces per-observer parallelism from 16; each partition stays ordered.
- `observation_reconnect: [base_delay: 1_000, max_delay: 20_000, healthy_stream_duration: 90_000]` tunes observation stream reopening (defaults 2,000/60,000/180,000 ms). Unhealthy streams double the delay to the cap, randomized in its upper half. Delivery or healthy duration resets backoff.
- `default_sink_type_id: :sql` changes the projection/reducer sink from `:mongodb`; `:in_memory`, `:none` and raw sink IDs are also accepted. `default_graph_sink_type_id: :in_memory_graph` changes graph storage from `:neo4j` (or supply a raw sink ID). Neither changes the event log's storage.
- `concurrency: [default: :optimistic, check_first_append: true]` checks the routed tail, including the empty first append. Defaults are `:none` and `false`; explicit append scope and event-source dimensions take precedence.

## Diagnostics

`watchdog: true` requests reconnection after 60,000 ms short of registered; tune with e.g. `watchdog: [unregistered_for: 90_000, check_every: 10_000]` (normally checks every quarter-period). `observer_lag: true` polls every 15,000 ms; e.g. `observer_lag: [interval: 30_000]` changes the cadence. Consume `[:chronicle, :observer, :lag]` telemetry (`lag`, `tail`, `last_handled`); both monitors are opt-in.

```elixir
alias Cratis.Chronicle.Connections.Lifecycle
lifecycle = Lifecycle.name_for(:dispatch)
{:ok, phase, connection_id} = Lifecycle.subscribe(lifecycle)
# Receive {:chronicle_lifecycle, phase, connection_id} transitions.
```

`Lifecycle.phase(lifecycle)` and `Lifecycle.connection_id(lifecycle)` read a snapshot. `Lifecycle.wait_until(lifecycle, :connected)` waits for a transport transition (`:registered` for the registration phase); use the registration result instead when a caller needs the rejection reason.

## Symptoms and causes

| Symptom | Cause and fix |
| --- | --- |
| Never reaches `:registered`; the log repeats `Chronicle session dropped: :stream_ended, reconnecting...` | The kernel requires credentials and the connection string has none, or they are wrong |
| Every append returns `{:error, {:incompatible_server, response}}` | The resolved contracts package is newer or older than the kernel. Align the two and commit `mix.lock` so the resolved version stays fixed |
| A call raises `ArgumentError` with `no persistent term stored with this key` | No client with that `name:` is running; fix the `:client` option or start order |
| The client fails while building its definitions | A declaration is contradictory. `EventSources.DuplicateEventSourceName` / `DuplicateEventStreamName`: two event sources, or two streams of one source, share a name. `Projections.VariantMustDeclareEntersOnEvent`: a variant has no `enters_on` event. `Projections.GlobalHandlerPropertyNotOnVariant`: a shared handler maps a field one of its variants lacks. `Confidentiality.PiiAndEncryptedCombinedNotSupported`: one field is marked both `pii` and `encrypted`; choose one. Fix the named module; do not rescue |
| `{:error, :not_connected}` | The client has no channel yet or is reconnecting; gate on `await_registration` |
| Credentials in a crash log | The client installs a log filter that redacts request headers and known credential values from gRPC crash reports at first connect. Reports logged before the first connect are not covered, so keep credentials out of your own log calls and process state |
