<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-host-requests.md -->
# Requests and observable transport in TypeScript


## Request configuration

```tsx
<Arc
    microservice="fleet"
    apiBasePath="/portal"
    httpHeadersCallback={accessTokenHeader}>
    <App />
</Arc>
```

`accessTokenHeader` is an application function defined outside the component; the token source is illustrative:

```ts
const accessTokenHeader = () => ({ Authorization: `Bearer ${session.accessToken}` });
```

- `microservice`: only when the backend consists of named services. The value travels as the `x-cratis-microservice` header, and as a query argument of the same name on WebSocket URLs and on the shared server-sent-events stream. A direct server-sent-events stream carries neither.
- `apiBasePath`: only when the deployment adds a prefix in front of the generated routes. Client-side routing has its own base in the router.
- **Served under a path prefix:** set `apiBasePath` for requests and the router's `basename` for routes, to the same prefix. The host's `basePath` configures nothing.
- `origin`: only for a backend on a different origin.
- `httpHeadersCallback`: for headers the application owns, such as a bearer token. Called as each request is sent, so new credentials apply to the next request. Keep the function stable (define it outside the component or memoize it). Never return `Accept-Language` from it: Arc sends the UI language itself from the host's `locale` (see [UI language](typescript-localization.md)).
- **Outside React**, only an outermost `<Arc>` writes `microservice`, `apiBasePath`, `origin` and the callback to the process-wide `Globals`. A host with a locale store skips this on the server or when the store is request-scoped. Use hooks inside a nested `<Arc>` to get its settings. An instance constructed with `new` uses the first three globals. Whether it sends the callback's headers depends on the request:
    - **A command:** yes, on execution and validation.
    - **A query's snapshot request** (`perform()`, on an observable query too): no.
    - **An observable query's subscription:** yes on polling requests and on the hub's subscribe and unsubscribe calls, as in the table below.

    No constructed instance gets the host's `locale` (see [UI language](typescript-localization.md)). To supply either, call `instance.setRequestDefaults({ httpHeadersCallback, locale })`. That call replaces the process-wide defaults for the instance, so pass the callback together with the locale; passing only one drops the other. For the same header, a callback set on one instance with `setHttpHeadersCallback` wins over those defaults.

Which requests carry those headers depends on the observable transport:

| Request | Carries `httpHeadersCallback` headers |
| --- | --- |
| Snapshot queries, commands, command validation, the identity request | Yes |
| Polling | Yes, on every poll |
| Server-sent events through the hub | Only the subscribe and unsubscribe calls; the event stream itself has none |
| Direct server-sent events, and every WebSocket (hub or direct) | No |

So a live query behind header-based authentication needs cookie authentication, an `eventSourceFactory` that adds credentials (server-sent events), or Polling. Cached results and open connections keep the old caller after credentials change; see Sign-in, sign-out and account switch in Identity and availability.

## Observable query transport

Server-sent events through a shared hub is the default of `<Arc>` and needs no configuration. (Without `<Arc>`, the core default is WebSocket.) Change it only for a reason:

```tsx
import { ObservableQueryTransferMode } from '@cratis/arc';
import { QueryTransportMethod } from '@cratis/arc/queries';

<Arc
    queryTransportMethod={QueryTransportMethod.WebSocket}
    queryConnectionCount={2}
    observableQueryTransferMode={ObservableQueryTransferMode.Full}
    queryCacheRetentionMs={0}>
    <App />
</Arc>
```

| Prop | Choose a non-default value when |
| --- | --- |
| `queryTransportMethod` | `WebSocket` when the infrastructure handles it better than server-sent events, or when the backend runs several instances and the load balancer does not keep a browser on one instance: with server-sent events the subscribe requests are separate calls that must reach the instance holding the stream, while WebSocket sends them on the stream's own connection. `Polling` when something cuts long-lived connections or the backend should scale to zero. Polling updates lag by the interval. |
| `queryConnectionCount` | Many concurrent live queries saturate one hub connection (server-sent events cap at four). |
| `queryDirectMode` | Each query must use its own endpoint instead of the hub: a direct server-sent-events stream with the default transport, a direct WebSocket with `WebSocket`. Polling is always per query. |
| `observableQueryTransferMode` | A consumer needs whole collections on every update (for example suspending observable collections). |
| `queryCacheRetentionMs` | Cached data must be dropped immediately on unmount (`0`) or kept longer than the default. |
| `eventSourceFactory` | The runtime has no global server-sent-events client, or the stream needs credentials the default client cannot send. |

A development proxy must forward the hub endpoints as well as the API routes, including upgrade and streaming support; see Development proxy.
