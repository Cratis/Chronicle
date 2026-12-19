---
name: cratis-arc-expose-query
description: Use when exposing a read model through Arc as a snapshot or live query, choosing its result shape or read-after-write consistency, or extending query execution. Not for writes, paging an existing query, query specs, or a stalled live subscription.
---
<!-- cratis-ai-managed: skills/cratis-arc-expose-query/SKILL.md -->

# Expose a read model as a query

A query answers a named question without changing application state. Associate it with the type the caller receives: a summary query belongs to the summary model, not to the entity from which it is calculated. Arc maps the declaration to an endpoint and supplies metadata for a typed client. The read model need not come from Chronicle.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path

1. Declare a read model and one uniquely named snapshot query. For example, **Permit by number** returns one parking permit or no match (names are illustrative).
2. Declare the permit number as a caller argument. Obtain storage and caller context on the server. Apply access restrictions and the number predicate **before** fetching data; a caller-supplied owner is not evidence of identity.
3. Return the model, not a hand-built HTTP response. Register or discover the query using the project's SDK. Match route settings in the host and proxy generator.
4. Generate the client with `cratis-arc-generate-proxies` (where installed). Write automated query specs with `cratis-specifications-exercise-backend`, which runs snapshot, observable and Chronicle-backed query scenarios through the real pipeline. Cover each case:
   - a matching number;
   - a well-formed number with no match: a successful empty answer;
   - an omitted required argument, or any supplied argument that cannot convert: 400 with a validation entry naming the argument, and the query method does not run;
   - a disallowed caller: a denial, not an empty answer;
   - a storage failure: still a failure, never an empty answer.

   For a live query, also observe, change the underlying data and confirm that the same subscription delivers the change. Specs that hand arguments straight to the pipeline do not exercise HTTP request reading, so check GET/QUERY argument binding (reserved names, empty values, routes) with an HTTP request against a host. Probing a deployed host (route prefix, SSE, WebSocket) is a separate transport check, not a substitute for these specs.

Choose live delivery only when the view must follow changes. Return the provider's observation or declare which changes invalidate the query; a loaded list wrapped in a stream does not observe storage. A projection-backed query immediately after a write can still return the old state.

## Capability catalog

### Declaration and request

- **Ownership and selection:** declare the returned model and discover eligible methods or explicitly register operations; select explicitly when unrelated factories must stay private.
- **Metadata:** override inferred name, namespace, identity, field types or discovery visibility when the public model differs from the storage type; describe consumed events when ownership cannot be inferred.
- **Result shape:** return one optional item for a lookup, a collection for a bounded list, a provider query or counted page for remote paging, or a supported stream of one or many for observation. See `cratis-arc-page-query` (where installed) before materializing an unbounded list.
- **Caller arguments:** declare name, wire type, collection element type, requiredness and defaults. Omission is not the same as malformed input. Use presence-aware binding when omitted and explicitly supplied values have different meanings.
- **Lists and maps:** use repeated GET keys for supported lists; use body arrays when commas are significant. Use a named object for a supported string-keyed map rather than flattening its members into separate arguments.
- **Execution inputs:** request services, caller, tenant, paging/sorting and cancellation through the execution context or dependency mechanism, not through public arguments.
- **Route:** prefer the conventional API prefix, package/namespace segments and query name; override prefix, segments skipped, inclusion of name or explicit path only for an established contract. Do not give two queries the same route.
- **Verb:** GET binds query-string arguments; QUERY carries `arguments`, `paging` and `sorting` in a body. Prefer QUERY for structured or URL-sensitive values; automatic preference permits fallback where supported. The host must enable the verb, including in CORS.
- **Request reader:** customize verb-specific decoding only for a nonstandard request contract; do not implement a reader for an ordinary search predicate.
- **Alternative endpoint:** use a controller when an existing HTTP contract requires custom response or routing; use an explicit low-level definition when generated discovery is unavailable. Do not assume either has model-bound proxy or full pipeline parity. Where the SDK wraps controller queries, they still get the result envelope and read-model interceptors; only an explicit native-response opt-out bypasses both.
- **MCP tool:** publish a finite query as a scoped tool for agent callers with `cratis-arc-expose-mcp-operation` (where installed); streaming queries are refused as tools. C#-only.
- **Transport metadata:** distinguish a request/response result from an observable result when return-type inference is insufficient.

### Execution and results

- **Availability:** gate an operation on feature availability; an unavailable dependency need not mean that the caller lacks permission.
- **Authorization:** require the appropriate policy or explicitly allow anonymous access. Admission and row visibility are separate decisions; use provider-side narrowing for row restrictions.
- **Validation:** apply typed argument rules before reading storage; distinguish conversion failures from business validation. Use a scoped validator when rules need request services.
- **Filters:** apply cross-cutting admission checks through the pipeline; keep access checks ahead of validation that could disclose protected information.
- **Renderer:** convert a provider-owned result to items and a count; filter before counting, sort before paging, and never cut an already paged result twice.
- **Interceptor:** transform each returned read model after rendering, including on live delivery; use the configured compliance integration rather than returning raw protected storage documents.
- **In-process execution:** invoke the pipeline by query identity and request to exercise admission, execution and result processing without HTTP. A direct method call tests only read logic. A server-rendered screen reads snapshot and live queries in process through the SDK's screen binding where one ships (your language reference names it): it takes the outcome from the bound result, never infers denial from empty data, and needs no HTTP self-calls or hand-written refresh handlers.
- **Envelope:** inspect success, authorization, validation, exceptions, readiness and paging before using data. Use correlation identity for diagnostics. Ready empty data is different from not ready, invalid input, retryable unavailability or a failed read.

### Live delivery

- **Current snapshot:** an observable with a synchronously readable current value can answer immediately. An ordinary notification source need not expose a current value even after it has emitted.
- **First-result wait:** request `waitForFirstResult` with a bounded `waitForFirstResultTimeout` when one emission is needed. A not-ready snapshot (202) is not an empty collection; handle timeout separately.
- **Storage observation:** observe the filtered collection, one identity or one match. Observe dependent collections too for joined views. MongoDB change streams require a replica set or sharded cluster.
- **Invalidation:** re-run on watched models, provider change notifications or explicit topics when the SDK offers invalidation rather than a value-producing source.
- **Application-owned stream:** supply a state holder for a readable initial value, a pending source until the first value, or a cancellable producer for externally driven updates. Release resources when the subscriber leaves.
- **Clock-driven results:** re-evaluate at calendar boundaries when the value can change without a write; a database change listener alone will miss the transition.
- **Direct SSE:** request `text/event-stream` on the query route for a single result stream.
- **Direct WebSocket:** upgrade the query route for a dedicated connection when supported and enabled by the host.
- **Multiplexing:** share subscriptions at `/.cratis/queries/ws` or `/.cratis/queries/sse`; SSE uses companion subscribe/unsubscribe requests because the stream is one-way.
- **Transfer mode:** deliver full snapshots or deltas; added, replaced and removed items require stable identity. A change set between deliveries is not an event log.
- **Emission guard:** recheck access at delivery when admission at subscription time is insufficient. Allow delivers, suppress skips one emission, deny-and-terminate ends access, unavailable ends the operation when the check itself could not run. Only a caller the transport can tell to retry sees unavailable as a retryable failure; every other caller sees it as unauthorized, so return it for a transient fault and never as a softer denial.
- **Subscription lifetime:** bind arguments and caller context at open; scope resources to the subscription and clean up on disconnect, cancellation, failure or completion.
- **Connection policy:** configure WebSocket enablement, allowed origins, keep-alive, handshake, connection and shutdown timeouts to match the deployment.
- **Load limits:** bound connections and subscriptions globally, per caller and per connection; bound inbound/outbound frames, bytes, queued emissions and retained removals. Do not enlarge buffers to hide a stalled consumer.
- **Health:** use the protected or opt-in query health feed for operational diagnosis; see `cratis-arc-diagnose-live-query` (where installed) for a subscription that stops updating.

### Chronicle-backed reads

- **Stored view:** a projection or reducer maintains state; declaring an Arc query does not. Prefer a provider query over that stored view for filtering, sorting and paging.
- **Keyed read:** ask Chronicle for the instance when the store should remain hidden or the model is computed on demand. Do not assume a keyed model supports listing every instance.
- **Observe versus watch:** observe the model when the caller needs its current value and updates; watch individual changes only when the consumer understands change sets.
- **Read after write:** a stored view follows the write with no bound on delay. For data that a screen's own commands change, expose an observable query; do not look for a setting that makes the write wait for the view (Arc C# commands have none). See `cratis-platform-deliver-slice`, `references/eventual-consistency.md`, for the choice by who reads next.
- **One read model per screen:** a query that joins two stored read models can return them at different positions in the event log. When the facts must agree, project one read model that carries everything the screen needs.
