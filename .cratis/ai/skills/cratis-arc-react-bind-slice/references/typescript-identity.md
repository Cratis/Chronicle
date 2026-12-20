<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-identity.md -->
# Identity and availability in React

## Contents

- Read the current user
- Typed identity details
- Gate by role
- Sign-in, sign-out and account switch
- Read next



Role names, detail properties and proxies are illustrative. Client-side checks only hide what the server would refuse; the server authorizes every query and command.

## Read the current user

```tsx
import { useIdentity } from '@cratis/arc.react/identity';

export function UserBadge() {
    const identity = useIdentity();
    if (identity.isLoading) return <span>…</span>;
    if (!identity.isSet) return <span>Not signed in</span>;
    return <span>{identity.name}{identity.isInRole('Planner') && ' (planner)'}</span>;
}
```

The identity exposes `id`, `name`, `roles`, `details`, `isSet`, `isLoading`, `isInRole(role)`, `refresh()`, `clearIdentity()`, `rehearsal` and `switching`. For a rehearsal banner use `useRehearsal()` (`rehearsal`, `isProduction`, `switching`). A command sent after the caller's rehearsal changed is refused with `409` and fails with a message that asks for a page reload; it was not run. Keep the loading branch: deciding access from a not-yet-loaded identity flashes the wrong UI. What the not-signed-in branch offers depends on what signs the user in: the application's own sign-in screen, or nothing at all behind Cratis AuthProxy (below).

## Typed identity details

Import the generated details class when the backend exposes one; it already carries the field metadata. Only define a local class with `@field` from `@cratis/fundamentals` on each property when no generated class exists. Register the constructor on the host; the generic argument alone does not configure deserialization.

```tsx
import { Arc } from '@cratis/arc.react';
import { useIdentity } from '@cratis/arc.react/identity';
import { StaffDetails } from './proxies';

function Region() {
    const identity = useIdentity<StaffDetails>();
    return <span>{identity.isSet && identity.details?.region}</span>;
}

export const App = () => <Arc detailsType={StaffDetails}><Region /></Arc>;
```

`useIdentity(StaffDetails)` deserializes for one consumer instead; `useIdentity(StaffDetails, defaults)` supplies details to use while no identity is set. Only `@field`-decorated properties are populated.

## Gate by role

```tsx
import { RequireRole } from '@cratis/arc.react/identity';

<RequireRole roles={['Planner', 'Dispatcher']} whileLoading={<Spinner />} forbidden={<p>Planners only.</p>}>
    <ScheduleButton />
</RequireRole>

<RequireRole<StaffDetails> allow={details => details?.region === 'north'}>
    <NorthRegionPanel />
</RequireRole>
```

`roles` passes when the user has any of them; `allow` is a predicate over the details and identity. When both are given, both must pass. With neither, everyone is denied; `allow={() => true}` admits any signed-in user whose identity carries details.

## Sign-in, sign-out and account switch

Request headers are read per request, but three things still belong to the previous caller after credentials change: the identity, cached query results (ordinary and Suspense), and open live connections. Clearing or refreshing the identity touches only the first; `reconnectQueries()` handles the other two.

```tsx
import { useContext } from 'react';
import { ArcContext } from '@cratis/arc.react';
import { useIdentity } from '@cratis/arc.react/identity';

const arc = useContext(ArcContext);
const identity = useIdentity();

const afterSignIn = async () => {          // the new session cookie or token is already in place
    await identity.refresh();
    arc.reconnectQueries();
};

const afterSignOut = () => {               // the session is already ended
    identity.clearIdentity();
    arc.reconnectQueries();
};
```

1. Change the credentials first: complete sign-in, end the session, or install the new token where `httpHeadersCallback` reads it.
2. Update the identity: `refresh()` after a sign-in or a backend change to roles or details (`isLoading` is true until it completes); `clearIdentity()` after a sign-out. `clearIdentity()` only resets the local identity to anonymous; it neither ends the session nor touches queries.
3. Call `reconnectQueries()` before caller-scoped data renders. It drops every cached result, closes the shared live connections and re-runs mounted queries with the current credentials. It does not keep cached results.
4. Arc resets no state in components that stay mounted: view models, drafts and command values stay. Two things do discard state: `RequireRole` replaces its children, unmounting them and their local state, with `whileLoading` while `refresh()` runs and with `forbidden` after `clearIdentity()`; and `refresh()` can reload the page (below). For an account switch, or when state may hold the previous caller's data, a full page load is the conservative default; it also suits a sign-out that redirects to a sign-in page.

While `refresh()` runs, the current identity stays in place and `isLoading` is true. Then:

- **Resolved:** the result, set or unset, replaces the identity and every `useIdentity` consumer re-renders. A 401, 403, 500 or other unsuccessful answer resolves to an unset identity. A 404 (no identity endpoint) falls back to a readable legacy identity cookie, so it can still resolve to a set identity.
- **Reloaded:** when the result is unset and the identity whose `refresh` you called was set, the provider also reloads the page so the host can redirect to sign-in. The promise still resolves, with the unset identity. Call `refresh()` on the current `useIdentity()` value.
- **Rejected:** a network error, or a response that could not be read even though the request succeeded: no reload, the provider's current identity stays, `isLoading` returns to false and the promise rejects. Catch it and decide what to show.

## Read next

- [`typescript-identity-proxy.md`](typescript-identity-proxy.md) — read when signing out behind Cratis AuthProxy, reading identity outside React or gating by availability.
