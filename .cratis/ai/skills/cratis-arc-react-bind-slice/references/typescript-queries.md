<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-queries.md -->
# Query hooks in React

## Contents

- Live list with the full state order
- Snapshot query with arguments and refresh
- Conditional query
- Changing arguments, page or sort
- Sorting
- Paging
- Suspense
- Read next



The examples use an illustrative visit-scheduling slice: `AllVisits` (observable collection), `VisitsForSite` (snapshot collection taking `{ siteId }`), `VisitDetails` (observable single item). Replace them with the application's own proxies and import each from the module the generator emitted (`./proxies` below stands for that module).

## Live list with the full state order

```tsx
import { AllVisits } from './proxies';

export function VisitList() {
    const [visits] = AllVisits.use();

    if (!visits.isAuthorized) return <p>You do not have access to visits.</p>;
    if (!visits.isValid) return <p>The request was not valid.</p>;
    if (visits.hasExceptions) return <p>Visits could not be loaded.</p>;
    if (visits.isPerforming || !visits.isReady) return <p>Loading visits…</p>;
    if (!visits.isSuccess) return <p>Visits could not be loaded.</p>;
    if (!visits.hasData) return <p>No visits are scheduled.</p>;

    return <ul>{visits.data.map(visit => <li key={visit.id.toString()}>{visit.title}</li>)}</ul>;
}
```

A single-item observable query returns `[result]` and `result.data` is the item.

For a Node backend, see `cratis-arc-expose-query` (`references/typescript.md`) for publishing a collection with `BehaviorSubject`. The observable proxy receives updates without polling.

## Snapshot query with arguments and refresh

```tsx
const [visits, perform] = VisitsForSite.use({ siteId });

<button onClick={() => perform()}>Refresh</button>
```

`perform(args?)` re-runs the request, optionally with new arguments. Changing the `args` passed to `use` also re-runs it. Each enabled mount of a snapshot query sends its own request (two components, two requests); the shared cache entry only supplies the last successful result to show while that request runs. A request started while another is still in flight on the same entry replaces it, and both waiting hooks get the replacing result. Otherwise `perform()` updates only the hook it came from: another component using the same query and arguments keeps its old result. Give the data one owner and pass the result and `perform` down, or use an observable query.

## Conditional query

```tsx
const hasSite = siteId !== undefined;
const [visits] = VisitsForSite.when(hasSite).use({ siteId: siteId! });

if (!hasSite) return <p>Choose a site.</p>;
```

The hook is still called on every render; the request and subscription start only while the condition is true. `when` offers `use`, `useWithPaging`, `useSuspense` and `useSuspenseWithPaging`. `useChangeStream` has no conditional form.

The condition only stops the hook from running the query by itself. The `perform` the hook returns still sends a request when it is called, so guard manual execution with the same condition (disable the refresh button, or return early).

## Changing arguments, page or sort

Every distinct combination of arguments, page, page size and sort order is its own cache entry, and for an observable query its own subscription, shared by every hook on that entry. When one of them changes, the hook switches entry in the same render:

- A hook disabled with `when` returns the default value as an empty, ready result and starts nothing by itself (a manual `perform()` still sends a request): branch on the condition before the result (see Conditional query).
- A query with a required argument missing sends no request and opens no subscription until the argument is set.
- An entry still in the cache shows its result at once, and an observable hook joins the subscription the entry already has.
- Otherwise the result is the query's default value with `isReady` false and `isPerforming` true. The previous rows are never carried over, so the state order above shows the loading branch; do not keep the old rows in component state to hide it.

**Filter typed by the user:** hold the input value in component state, debounce it, and pass the debounced value as the query argument. Each new value passed straight through is another entry with its own request or subscription; only a value whose entry is still cached is reused.

```tsx
const [text, setText] = useState('');
const [filter, setFilter] = useState('');

useEffect(() => {
    const timer = setTimeout(() => setFilter(text), 300);
    return () => clearTimeout(timer);
}, [text]);

const [visits] = VisitsMatching.use({ filter });
```

`VisitsMatching` is an illustrative observable query whose `filter` argument is optional; the delay is the application's choice. An empty string counts as missing for a required argument, and a query with a missing required argument is not sent, so an empty filter only lists everything when the backend declares the argument optional.

## Sorting

```tsx
const [visits, setSorting] = AllVisits.use(AllVisits.sortBy.scheduledFor.ascending);

<button onClick={() => setSorting(AllVisits.sortBy.title.descending)}>Sort by title</button>
```

The setter takes one `Sorting`, not a field and direction separately. For a dynamic field, import `Sorting` and `SortDirection` from `@cratis/arc/queries` and `await setSorting(new Sorting(field, SortDirection.descending))`; `Sorting.none` clears it.

For a query with parameters, sorting is the second argument: `VisitsForSite.use({ siteId }, VisitsForSite.sortBy.scheduledFor.ascending)`. Sorting is applied by the server before paging.

## Paging

```tsx
const [visits, setSorting, setPage, setPageSize] = AllVisits.useWithPaging(25);
const { page, totalPages, totalItems } = visits.paging;

<button disabled={page === 0} onClick={() => setPage(page - 1)}>Previous</button>
<span>{page + 1} of {totalPages} ({totalItems} visits)</span>
<button disabled={page + 1 >= totalPages} onClick={() => setPage(page + 1)}>Next</button>
```

A snapshot query returns `[result, perform, setSorting, setPage, setPageSize]`. Pages are zero-based.

## Suspense

Use suspending hooks for snapshot queries and single items.

```tsx
import { QueryBoundary } from '@cratis/arc.react/queries';
import { VisitsForSite } from './proxies';

function SiteVisits({ siteId }: { siteId: string }) {
    const [visits] = VisitsForSite.useSuspense({ siteId });
    if (!visits.isValid) return <p>Check the site and try again.</p>;
    if (!visits.isSuccess) return <p>Visits could not be loaded.</p>;
    if (!visits.hasData) return <p>No visits.</p>;
    return <ul>{visits.data.map(visit => <li key={visit.id.toString()}>{visit.title}</li>)}</ul>;
}

export const SiteVisitsPanel = ({ siteId }: { siteId: string }) => (
    <QueryBoundary
        loadingFallback={<p>Loading visits…</p>}
        onError={({ isQueryUnauthorized }) => isQueryUnauthorized
            ? <p>You do not have access to visits.</p>
            : <p>Visits could not be loaded.</p>}>
        <SiteVisits siteId={siteId} />
    </QueryBoundary>
);
```

Thrown failures (exceptions, unauthorized) reach the boundary; invalid and other unsuccessful results are returned, so the component still branches on `isValid` and `isSuccess`. `reset()` only resets the boundary and replays the cached failure, so offer retry with the ordinary hooks and their `perform()` instead. With an application-owned `<Suspense>`, use `QueryErrorBoundary` (same `onError` and `fallback` props) for the failure half.

Suspending hooks keep their own caches, outside the retention window and query scopes; `perform` clears the cached result. Tests call `clearSuspenseQueryCache()` and `clearSuspenseObservableQueryCache()` in teardown.

## Read next

- [`typescript-queries-streams.md`](typescript-queries-streams.md) — read when consuming a change stream, showing one busy flag for several queries or handling a dropped live connection.
