<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/csharp.md -->
# Expose an Arc query in C#

- [`csharp-declare.md`](csharp-declare.md) — read when declaring a read model and its queries: method rules, return shapes, arguments and injected services.
- [`csharp-route-options.md`](csharp-route-options.md) — read when setting the route or HTTP method, binding query options, or running a query in process.
- [`csharp-observable.md`](csharp-observable.md) — read when the query is observable: provider sources, change delivery and subscriptions.
- [`csharp-live-guards.md`](csharp-live-guards.md) — read when a live query needs emission guards, row narrowing or clock-driven re-evaluation.
- [`csharp-filters.md`](csharp-filters.md) — read when adding query filters, renderers, read-model interceptors or serving a Chronicle-backed read model.


`ParkingPermit`, `PermitId` and the other names below are illustrative; use the application's own domain language.

## Common mistakes

- Making the query an instance method instead of `public static`.
- Placing a C# optional (default-valued) parameter before a required service parameter. Nullable alone does not make a parameter optional in C#.

## Not supported in this SDK

- No `id`/`consumes`/field-type metadata on `[ReadModel]`: model CLR properties explicitly, keep a stable `Id` for delta delivery, and configure event consumption on the projection or reducer.
- No presence-preserving flag on a model-bound parameter. Use a separate explicit criterion when “omitted” differs from “use this default”. No arbitrary nested DTO binding: use scalar arguments or an MVC action for that contract.
- No declarative watch/topic list on a query. Compose provider observations or return a subscription-owned subject that emits refreshed data on notifications.
- No model-bound attribute to force a transport independently of result type, or built-in counted-page return wrapper for these methods. Return a supported subject for live delivery or `IQueryable<T>` for provider paging.
- No observable query in an ahead-of-time compiled host unless its element type is registered. Arc's source generator (it ships with the Arc package) does that for each model-bound query returning `ISubject<T>` or `IAsyncEnumerable<T>` in the project it builds, and is the supported way to register. An unregistered element type fails there with `MissingObservableQueryElementType`, naming the type. The registration alone does not make the whole application ahead-of-time compatible.
- No per-caller hub quotas or frame-byte limits in `QueryOptions`. Bound emissions there and enforce additional connection and request limits at the host or gateway.
