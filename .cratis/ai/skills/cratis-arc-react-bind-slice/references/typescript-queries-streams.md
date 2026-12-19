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

Arc reconnects on its own and re-subscribes the mounted queries; a screen needs no code for it. The schedule depends on the transport:

- **WebSocket connections and the shared server-sent-events stream:** the first retry comes after one second and each further retry waits half a second longer, up to ten seconds. A successful connection resets the count. After 100 failed attempts in a row Arc stops retrying that connection. Open it again with `reconnectQueries()` from the Arc context or a page reload. A query that subscribes on a shared connection afterwards also reopens it; do not rely on that.
- **A direct server-sent-events stream:** the browser's `EventSource` reconnects by its own rules; Arc applies no schedule and no attempt limit.
- **Polling:** there is no connection to restore; failed polls back off within the configured polling options and continue.

When updates stop arriving, diagnose with `cratis-arc-diagnose-live-query` (where installed).
