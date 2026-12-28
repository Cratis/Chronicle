<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/typescript-provenance.md -->
# Identity, causation and correlation on appended events

Every append records who caused it, why, and which operation it belongs to. The client reads all three from process-wide singletons exported by `@cratis/chronicle`; each is scoped to the active async call, so nothing is threaded through function signatures. These values are event metadata, **not** authentication or authorization: decide access before appending. Names are illustrative.

## Default: scope them where the request starts

```ts
import { CausationType, CorrelationId, Identity, causationManager, correlationIdManager, identityProvider } from '@cratis/chronicle';

app.use((req, res, next) => {
    const actor = new Identity(req.auth.sub, req.auth.name, req.auth.userName);
    const correlation = acceptedCorrelation(req) ?? CorrelationId.create();
    identityProvider.run(actor, () =>
        correlationIdManager.run(correlation, () =>
            causationManager.run(new CausationType('Dispatch.ShipOrder'), { operation: 'ship-order' }, () => next())));
});
```

`run` isolates the callback and its async children and restores the caller's value afterwards, also when the callback throws. Appends inside need no extra options.

| Singleton | Members | Without a scope |
| --- | --- | --- |
| `identityProvider` | `run(identity, callback)`, `getCurrent()`, `setCurrentIdentity(identity)`, `clearCurrentIdentity()` | `Identity.system` |
| `causationManager` | `run(type, properties, callback)`, `run(callback)` (isolate without adding a link), `add(type, properties)`, `getCurrentChain()`, `root`, `defineRoot(properties)` | The root link only |
| `correlationIdManager` | `run(id, callback)`, `runWithout(callback)`, `current`, `scoped` (`undefined` when none), `setCurrent(id)`, `clear()` | A new ID per append |

- **Identity:** `new Identity(subject, name, userName?, onBehalfOf?)`. The subject is the stable identifier; the name is display text. Chain `onBehalfOf` for delegation and call `withoutDuplicates()` to collapse repeated subjects. `Identity.system`, `Identity.notSet` and `Identity.unknown` are the well-known values. This is the responsible actor, not the compliance subject of the event.
- **Causation:** properties are a string-to-string map. Call `causationManager.defineRoot({ application: 'dispatch' })` once at startup to describe the process. The client adds its own link for each append, compensation and redaction. Property values are stored in clear text and survive erasing a subject's key, so never record a real path, query string or other personal value.
- **Node HTTP requests:** `withRequestCausation(request, handler, { routeTemplate: '/orders/:id' }, { causationRequestDetails: 'routeTemplateOnly' })` adds a request link and resolves the namespace for the handler. `routeTemplateOnly` stores the method and the template you supply; pass the router's pattern, never the actual path. The default `all` also stores the path, query string and route values. The option applies per call, so set it in every handler whose URLs can contain personal data.
- **Correlation:** `new CorrelationId(value)` wraps an accepted GUID; `CorrelationId.create()` makes a new one. An explicit `correlationId` append option wins over the scope. A correlation ID groups work; it is not a retry or idempotency key.
- **Alternatives:** `setCurrentIdentity`, `add`, `setCurrent` and their clear methods change the current context without restoring a parent. Use them only where `run` cannot wrap the work.

The client always reads the exported singletons; a custom class implementing `IIdentityProvider` or `ICausationManager` is never consulted.

## Rename an identity

```ts
await store.identities.rename(subject, 'New display name');
```

The subject stays. Events read in this namespace resolve the new display name; stored read model values are not rewritten. An unknown subject is a no-op, and the SDK does not surface a refusal returned in the command result. Use it when a person changes name, never to reassign events to someone else.
