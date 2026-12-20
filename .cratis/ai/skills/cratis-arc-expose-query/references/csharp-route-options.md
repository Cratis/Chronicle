<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/csharp-route-options.md -->
# Route, options and in-process queries in C#


## Route and HTTP method

Under `ArcOptions.GeneratedApis`, `RoutePrefix` defaults to `api`, `SegmentsToSkipForRoute` to zero, and `IncludeQueryNameInRoute` to true. If the name is disabled Arc still includes it to distinguish queries sharing a location. Match proxy generation to these settings.

`[Path]` replaces the conventional route. On a method it wins over `[Path]` on the read model. The API prefix is not prepended to an explicit path.

```csharp
[Path("/api/permits/by-zone")]
public static ISubject<IEnumerable<ParkingPermit>> PermitsInZone(ZoneName zone, IMongoCollection<ParkingPermit> collection) =>
    collection.Observe(permit => permit.Zone == zone);
```

Every query is served on GET and on HTTP QUERY (arguments in a JSON body). `[QueryHttpMethod]` chooses which one the generated client uses; it does not disable the other verb.

```csharp
[QueryHttpMethod(QueryHttpMethod.Query)]
public static IQueryable<ParkingPermit> Search(string text, IMongoCollection<ParkingPermit> collection) =>
    collection.AsQueryable().Where(permit => permit.Zone.Value.Contains(text));
```

| Value | Client behaviour | Use when |
| --- | --- | --- |
| `Get` | Arguments in the query string | The default; needs no attribute |
| `Query` | Arguments in the body, no fallback | Arguments are long or must stay out of URLs |
| `Auto` | QUERY first, GET when the path answers 405 or 501 or the request fails | A gateway may not pass QUERY and the arguments are safe in a URL |

The attribute on the read model sets the default for its queries; a method-level attribute wins. Set `ArcOptions.GeneratedApis.EnableQueryHttpMethod = false` to map GET only.

A QUERY request uses `Content-Type: application/json`, for example `{"arguments":{"text":"north"},"paging":{"page":0,"pageSize":20},"sorting":{"field":"id","direction":"asc"}}`. Permit QUERY through the gateway and CORS policy. The built-in body reader sets `Cache-Control: no-store`.

For a different verb/format implement `IQueryRequestReader`. For example, a discoverable reader for a private gateway can declare `HttpMethod => "SEARCH"`, `EndpointNamePrefix => "Search"`, `RequestBodyType => typeof(SearchEnvelope)`, `IncludeInApiDescription => false`, and `ResponseCacheControl => "no-store"`. Its `Task<QueryRequest> Read(IHttpRequestContext context, IQueryPerformer performer)` decodes the format to `new QueryRequest(arguments, paging, sorting)` using the performer's parameter metadata. Use a distinct verb; disabling the QUERY verb in generated APIs filters out all non-GET readers.

For an existing MVC contract, map an attribute-routed controller action instead, e.g. `[HttpGet("/status/permits"), AspNetResult] public IActionResult Status() => Ok(new { available = true });`. `[AspNetResult]` (namespace `Cratis.Arc`) requests native MVC responses; do not consume these as Arc query envelopes. It also bypasses read-model interception.

An ordinary controller GET that Arc wraps (no `[AspNetResult]`) turns a returned null into a failed result, not a successful absence and not a 404. Its diagnostic text shows only where exception details are exposed (Development by default) and is redacted elsewhere; do not turn on exception details to see it. To represent absence, return a collection (empty means no match), return a non-null response model that carries absence in its data, or use `[AspNetResult]` with `ActionResult<T>` returning `NotFound()` or `Ok(...)` and consume it as plain MVC. Alternatively move the read to a model-bound query, where a null `T?` is a successful no-match. Never turn storage exceptions into null or empty results.

## Options

Bind `Cratis:Arc:Query` or set `ArcOptions.Query`:

| Option | Default | Meaning |
| --- | --- | --- |
| `KeepAliveInterval` | 30 seconds | Idle hub keep-alive; a nonpositive interval disables it |
| `AllowedWebSocketOrigins` | unset (any origin) | Once set, only same-origin, listed origins and requests without `Origin` connect; others get 403 |
| `MaxQueuedEmissionsPerSubscription` | 256 | Includes the emission in progress; overflow ends the subscription (direct: closes the connection) |

`ArcOptions.QueryHealth` (`Cratis:Arc:QueryHealth`) secures the live health feed at `/.cratis/queries/health` with `RequireAuthentication` and `Roles`. Outside Development the feed requires authentication by default.

`"AllowedWebSocketOrigins": []` in configuration leaves the option unset, so the check stays off. List at least one origin there, or assign an empty list in code to allow the application's own origin and requests without an `Origin` header, and nothing else. Arc takes the application's own origin from the `Host` header and the connection scheme as ASP.NET Core sees them: behind a reverse proxy that rewrites `Host` or terminates TLS, apply forwarded headers (`UseForwardedHeaders`) or list the public origin, otherwise the browser's own-origin connections get 403. Loopback gets no special treatment, so list a development proxy on another port. When cookie authentication is configured and the option is unset, the host logs a warning at startup; set the option in every application that authenticates browsers with cookies.

Origins must be valid origins or `*`; queue capacity must be positive. Health `Roles` accepts comma-separated alternatives and forces authentication in every environment.

`transferMode: "full"` sends full snapshots; `"delta"` sends a snapshot first and then changes; omission retains snapshots alongside subsequent changes. This contract is for subject-backed collections on the hub. Delta delivery is chosen by the subscriber, not the server: the hub compares consecutive collection results by each item's `Id` property and sends added, replaced and removed items. Give list read models a stable `Id`; without one every emission is a full list.

Comparison costs time proportional to the list. A producer that already knows which items changed (one watching a change stream, for example) states the delta instead: emit `new ObservedCollection<ParkingPermit>(items, changes)` (`Cratis.Arc.Queries`) in place of the plain list, where `items` is still the whole current list and `changes` holds one `new CollectionChange(CollectionChangeKind.Replaced, permit.Id)` per changed item (`Added`, `Replaced` or `Removed`, with the item's `Id` value). Pass `null` for `changes` when the producer does not know the delta (the initial result, a re-read): the hub then falls back to comparing that emission with the previous one. A subscription's first emission is always delivered as the whole list, whatever `changes` says. `ObservedCollection<T>` implements `IHaveKnownChanges`; implement that interface on your own collection type only when you cannot use it. The hub skips a change whose `Id` is in neither the current nor the previous list, so never state a change the list does not reflect.

## Run a query in process

`IQueryPipeline.Perform(queryName, arguments, paging, sorting, serviceProvider)` runs a query by its fully qualified name through the same filters, renderer and interceptors as HTTP and returns a `QueryResult`. Calling the static method directly skips all of them, so it proves the read logic but not discovery, binding or authorization.

For example, `var result = await pipeline.Perform(queryName, arguments, Paging.NotPaged, Sorting.None, scopedServices, token);`. Use `result.Data` and `result.Paging` only after `IsSuccess`. Check `IsAuthorized` and `AuthorizationFailureReason`, `IsValid` and `ValidationResults`, `HasExceptions` and `ExceptionMessages`, and `IsRetryable` before treating `!IsReady` as pending. Record `CorrelationId` when diagnosing failures; a ready null or empty answer is not a retry signal.
