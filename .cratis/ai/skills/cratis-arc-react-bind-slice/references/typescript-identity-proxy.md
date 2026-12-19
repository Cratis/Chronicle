<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-identity-proxy.md -->
# AuthProxy, identity outside React and availability in TypeScript


## Behind Cratis AuthProxy

When Cratis AuthProxy fronts the application (`cratis-authproxy-configure` where installed), the proxy owns sign-in, sign-out and tenant selection; the application has no login route and no login screen.

- **Sign-in.** An unset identity is not proof that the proxy refused the caller: any unsuccessful identity request resolves to unset as well (see Resolved above). Show the not-signed-in element and let the proxy decide on the next page navigation. A page navigation to a protected path starts sign-in; a background request such as `fetch` is refused with a status code instead and never shows a sign-in page. Never link to an application `/login`.
- **Sign-out.** Navigate the whole page: `window.location.href = '/.cratis/logout'`. The proxy ends the session and returns the browser to the application root. Never call the endpoint with `fetch`, and no `clearIdentity()` or `reconnectQueries()` is needed, because the page is replaced. To land elsewhere, add `?redirect=` with either a path on the same site (starting with a single `/`) or an absolute `http` or `https` URL whose origin the proxy allows (the site the user is on always is). A missing or disallowed target falls back to the root.
- **Tenant switcher.** Offer one only when the `.cratis-tenants` cookie lists more than one tenant. Its value is a URL-encoded JSON array of `{ id, name }`; a user with a single tenant has no such cookie. Switch with a page navigation to `/.cratis/select-tenant?tenantId=<id>&returnUrl=<current path>`.

## Outside React

`IdentityProvider` from `@cratis/arc/identity` serves code with no component, such as a route guard or a startup module:

- `await IdentityProvider.getCurrent(StaffDetails)` returns the identity. A set identity is kept in memory and returned without another request. An unset identity or a failed request is not kept, so the next call asks the server again. The details class is optional.
- `await IdentityProvider.refresh(StaffDetails)` asks the server again.
- `IdentityProvider.clearCache()` forgets the cached identity after a sign-out. `clearIdentityCookie()` is deprecated and does the same; use `clearCache()`.

Inside a component, use `useIdentity()`.

## Availability

Availability decides whether a part of the application is offered to the current tenant or user at all, and changes live. It needs a backend that serves availability and proxies that carry their part; see Generated metadata in the main reference for which backends do and what to use otherwise.

```tsx
import { RequireAvailable, useAvailableItems, useIsAvailable } from '@cratis/arc.react/availability';
import type { AvailabilityPart } from '@cratis/arc/availability';
import { AllVisits, ScheduleVisit } from './proxies';

// Opt in on the host; without `availability` everything counts as available and the server is not asked.
<Arc availability>
    <App />
</Arc>

<RequireAvailable part={AllVisits} whileLoading={<Spinner />} unavailable={<NotOffered />} suspended={<Paused />}>
    <VisitList />
</RequireAvailable>

const availability = useIsAvailable(ScheduleVisit, { siteId });
<button disabled={!availability.isKnown || !availability.isAvailable}>Schedule visit</button>

type NavEntry = { href: string; label: string; part?: AvailabilityPart };
const entries: NavEntry[] = [{ href: '/', label: 'Home' }, { href: '/visits', label: 'Visits', part: AllVisits }];
const partOf = (entry: NavEntry) => entry.part;

export const Navigation = () => {
    const links = useAvailableItems(entries, partOf);
    return <nav>{links.map(link => <a key={link.href} href={link.href}>{link.label}</a>)}</nav>;
};
```

- Availability in the client is presentation only. The server refuses every command and query for a part that is not available or suspended, whatever the client shows.
- Without the provider, everything is available. With it, nothing is reported available until the first decision arrives.
- `useIsAvailable` returns `isAvailable`, `isKnown`, `isNotAvailable`, `isSuspended` and `reason`. Treat `!isKnown` as pending, not as available. Pass the same argument values the execution will use.
- `suspended` means an operator paused the part; it lifts without a reload. Report it differently from "not offered" and from "not permitted". On a screen, show it through `RequireAvailable`'s `suspended` slot, which falls back to `unavailable` when omitted.
- `RequireAvailable` takes `args` for a part whose availability depends on argument values. `useAvailability()` returns the decision object for custom checks, with `isAvailable(part)`, `availabilityOf(part)` and `filter(items, partOf)`.
- `useAvailableItems` is the default for navigation and menus. It keeps entries without a part (return `undefined` from the selector) and drops entries whose part is not available, suspended or not yet known, so a gated link never flashes. Declare the entries and the selector outside the component, or memoize them; inline values recompute the filtered list on every render.
- A command result reports the same refusals as `isNotAvailable` and `isSuspended`.
- For navigation by structure, set the MSBuild property `CratisAvailabilityTree` to a file path; the proxy generator writes an `availability` shape there, and `useAvailability(availability)` returns a typed tree (`tree.Module.Feature.Slice.isAvailable`, `reason`). A level is available when any part below it is.
