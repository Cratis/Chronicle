<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-queries-streams.md -->
# Change streams and live connections in TypeScript


## Change stream

```tsx
import { useEffect } from 'react';
import { AllVisits } from './proxies';

export function VisitMarkers({ layer }: { layer: MarkerLayer }) {
    const changes = AllVisits.useChangeStream(visit => visit.id.toString());   // a ChangeSet: added, replaced, removed

    useEffect(() => {
        changes.added.forEach(visit => layer.add(visit.id.toString(), visit.location));
        changes.replaced.forEach(visit => layer.move(visit.id.toString(), visit.location));
        changes.removed.forEach(visit => layer.remove(visit.id.toString()));
    }, [changes]);

    return null;
}
```

For a query with parameters the arguments come first: `VisitsForSite`-style observable queries use `useChangeStream({ siteId }, visit => visit.id.toString())`. A change set the server provides wins, even for the hook's first result and on a Full-mode host. Without one, the first result (which an already-warm cache can supply) and every Full-mode result list all current items under `added`; later Delta results are diffed against the previous one. A diff compares membership and content, not order, so a reorder alone reports nothing, and new arguments or a new sort can list items under `removed` that merely left the result, with no domain deletion. Use the stream to keep an external collection's members in sync (`MarkerLayer` stands for any external view), never to announce domain events; when order or Arc paging matters, use the ordinary observable result. The key selector is used only when the hook diffs two results itself. In Delta mode the .NET backend sends change sets only for items with an `Id` property; the hook takes such a change set as is (without re-diffing) and rebuilds its collection by matching items on `id`. A collection whose items have no `Id`, and a sorted or paged one whose order a change set cannot keep, gets full snapshots instead, which the hook diffs with the key selector.

## One busy flag for several queries

```tsx
import { useState } from 'react';
import { QueryScope } from '@cratis/arc.react/queries';

export function VisitsScreen() {
    const [busy, setBusy] = useState(false);
    return (
        <section aria-busy={busy}>
            {busy && <p role="status">Loading…</p>}
            <QueryScope setIsPerforming={setBusy}>
                <VisitSummary />
                <VisitList />
            </QueryScope>
        </section>
    );
}
```

Inside the scope, `useQueryScope()` returns the same aggregated `isPerforming`.

## When the live connection drops

Arc reconnects on its own and re-subscribes the mounted queries; queries keep their last result meanwhile, and a screen needs no code for it. The schedule depends on the transport:

- **WebSocket connections, direct or shared, and the shared server-sent-events stream:** the first retry comes after one second and each further retry waits half a second longer, up to ten seconds. A successful connection resets the count. After 100 failed attempts in a row, about 15 minutes, Arc stops retrying that connection. Every query on that connection then gets a failed result: `isSuccess` false, `isRetryable` true, `errorCode` equal to `observableQueryConnectionAbandoned` (from `@cratis/arc/queries`; a package without that export does not report this) and `data` without the last rows. Show that the connection was lost rather than an empty list. Arc tries again when the browser comes online, the page becomes visible or a new query subscribes on the same shared connection, and mounted queries then receive fresh results. `reconnectQueries()` from the Arc context does it on demand. An observable Suspense query that already received data does not report it.
- **A direct server-sent-events stream:** the browser's `EventSource` retries network errors by its own rules, without a limit. When the browser closes the stream for good, for example after a 502 from a proxy, Arc reopens it on the schedule above and reports the same failed result when it gives up.
- **Polling:** there is no connection to restore; failed polls back off within the configured polling options and continue.

When updates stop arriving, diagnose with `cratis-arc-diagnose-live-query` (where installed).
