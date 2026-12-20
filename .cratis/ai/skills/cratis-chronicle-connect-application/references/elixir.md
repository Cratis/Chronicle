<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/elixir.md -->
# Connect a supervised Elixir workload

Use the `:cratis_chronicle` Mix dependency, a reachable kernel and a compiled OTP application containing the artifacts to register. Names below are illustrative. Put this child in the application supervisor, before workers that depend on Chronicle:

```elixir
{Cratis.Chronicle.Client,
 name: :dispatch, otp_app: :dispatch_app, event_store: "dispatch",
 namespace: "north", connection_string: System.fetch_env!("CHRONICLE_URI"),
 skip_tls_validation: false}
```

Supply a TLS endpoint and the appropriate credentials at runtime. The supervisor owns connection and shutdown; drain dependent work first. For an explicitly owned tree, `{:ok, pid} = Cratis.Chronicle.Client.start_link(opts)` and `Supervisor.stop(pid)` bracket its lifetime. Without overrides the client name is `Cratis.Chronicle.Client`, store `"default"`, namespace `"Default"` (case matters).

## Readiness and partition checks

In dependent startup code, gate work on `Cratis.Chronicle.Client.await_registration(:dispatch)`. Only `:ok` means registered. `{:error, :timeout}` means the caller's wait expired (30,000 ms by default; e.g. pass `60_000` as the second argument). `{:error, {:failed, status}}` means registration stopped: inspect the failing stage/definition. `Client.registration_status(:dispatch)` (alias `Cratis.Chronicle.Client`) reports `state`, `attempts`, `error`, `next_retry_in`; `:registering` with an error may still retry. Neither registration nor a live channel proves observers are current.

```elixir
alias Cratis.Chronicle.{EventSequences.EventLog, EventStores}
{:ok, stores} = EventStores.get_all(client: :dispatch)
{:ok, namespaces} = EventStores.get_namespaces(client: :dispatch, event_store: "dispatch")

# Wiring test only: fresh source_id, registered event struct, disposable namespaces
scope = [client: :dispatch, namespace: "wiring-a"]
:ok = EventLog.append(source_id, event, scope)
{:ok, [_]} = EventLog.get_for_event_source(source_id, scope)
{:ok, []} = EventLog.get_for_event_source(source_id, Keyword.put(scope, :namespace, "wiring-b"))
```

Compatibility is checked when an append is admitted, not when the client connects: a client can be connected and registered and still be unable to write. Against a kernel that does not serve the client's contracts every append returns `{:error, {:incompatible_server, response}}`, and `response` lists the incompatibilities and the kernel's version. It is a deployment mismatch: align the resolved `cratis_chronicle_contracts` package with the kernel release instead of retrying. `{:error, {:compatibility_check_failed, reason}}` means the kernel could not be asked; that one is transient and the next append checks again.

The client selects the store; pass an authorized namespace on scoped calls, including in background tasks. Check store and namespace lists when investigating misrouting. For connection and registration tuning see [Client policies](elixir-policies.md). `Cratis.Chronicle.Patterns` queries behavior the kernel has mined from recorded events; read [behavior patterns](elixir-patterns.md) only when asked for that.

## Not supported in this SDK

- Implicit namespace resolvers and automatic request middleware — authenticate in the application, map the principal to an authorized namespace, and pass it explicitly. No global append-context provider option: pass `identity: identity, causation: entries, correlation_id: id` on `EventLog.append/3` when supplying audit context.
- Store-handle cache eviction or namespace ensure/remove on `EventStores` — route through the correct client, and use authorized administration for namespace management.
- Borrowed channels, client connect deadline or independent client send/receive size settings — supervise an owned client, bound the readiness wait, bound payloads at the application boundary. `:grpc_options` forwards connect options to `GRPC.Stub.connect/2`; it is not a pair of message-size controls.
- Deployment/event-types-only registration modes, DI activator or serverless preset — select explicit artifact modules for the process, use OTP services for dependencies, and omit observers in short jobs. `:registration` configures retries, not a registration mode.
- Client-wide naming/serialization, unit-of-work lifecycle, reactor outcome overrides, or program/build identity settings — define contracts and transaction boundaries in application code, implement handler behavior there, and attach deployment metadata to application telemetry.
