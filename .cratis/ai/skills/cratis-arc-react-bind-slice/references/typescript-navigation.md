<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-navigation.md -->
# Routes, layout and menu in an Arc React application

## Contents

- Routes
- Layout route
- Menu
- Routes outside the shell
- Unknown URL
- Record screens
- Shell-wide values
- Avoid

Arc does not route; the application uses React Router (`react-router-dom`), mounted inside the Arc host as shown in Provider order in [Host setup](typescript-host.md). Paths, features and component names below are illustrative.

## Routes

Declare the routes in `App.tsx`, one per feature composition page (see [Where frontend files go](typescript-structure.md)). A page reaches its dialogs and sub-screens itself; they get no route.

## Layout route

A parent route without a path renders the shell (top bar, menu) and an `<Outlet />`; the feature routes are its children, so the shell is written once.

```tsx
<Routes>
    <Route element={<DefaultLayout menu={menu} />}>
        <Route path="/" element={<Home />} />
        <Route path="/vehicles" element={<Vehicles />} />
        <Route path="*" element={<PageNotFound />} />
    </Route>
    <Route path="/signed-out" element={<SignedOut />} />
</Routes>
```

Inside the layout, wrap the outlet in an error boundary so a page that fails to render leaves the shell and the menu on screen:

```tsx
import { ErrorBoundary } from '@cratis/components/Common';
import { Outlet, useLocation } from 'react-router-dom';

const location = useLocation();

<main>
    <ErrorBoundary key={location.pathname}>
        <Outlet />
    </ErrorBoundary>
</main>
```

- **Use the Components `ErrorBoundary`.** It already covers reporting, a fallback and retry, so do not write your own boundary class. Its full prop contract is in `cratis-components-choose-control` (where installed).
- **Key the boundary by the path.** A boundary that has caught an error keeps showing its fallback until it is reset. Without the key, choosing another menu entry would still show the fallback; with it, a new path mounts a fresh boundary.
- **Report with `onError`.** `onError={(error, errorInfo) => report(error, errorInfo.componentStack)}` receives each caught render error and React's component stack. Supplying it replaces the default `console.error`, so the handler must log or report the error itself. Keep it free of state updates in the failed subtree.
- **Recover with `fallback` and `onReset`.** `fallback` is a node, or a function `reset => <RetryPanel onRetry={reset} />` that receives the reset callback. Omitted, the boundary shows a generic message with a "Try again" button. `reset` calls `onReset` and then renders the children again. Clear whatever made the render fail in `onReset`, for example a cached value or a selection; otherwise the same error is thrown again at once.
- **Key and reset differ.** A changed `key` remounts the boundary and everything in it and does not call `onReset`. `reset` keeps the boundary mounted, but the failed children still mount fresh, because the fallback replaced them.
- `ErrorBoundary` catches errors thrown while rendering, not errors in event handlers or asynchronous work. Expected command and query failures arrive as results, but a call can still reject, so keep a `catch` in the handler and show the failure there (see [Commands](typescript-commands.md)).

## Menu

Keep the menu as data (label, target path, icon) declared beside the routes, outside the component, and pass it to the layout. One entry per feature route.

To hide entries the user cannot use, filter the same data: by availability with `useAvailableItems`, or by role with the identity's `isInRole` (see Availability and Gate by role in [Identity and availability](typescript-identity.md)). Hiding an entry is presentation only; the server still authorizes every request.

## Routes outside the shell

A screen without the shell (a sign-in callback, a print view, a signed-out page) is a sibling of the layout route, not a child, as `/signed-out` is above.

## Unknown URL

Add a catch-all child route (`path="*"`) that renders a recovery page with a way back. Without it an unknown URL matches no route and nothing is rendered.

## Record screens

Put the record's identity in the path (`/vehicles/:vehicleId`), so the screen survives a reload and can be linked to.

```tsx
import { Guid } from '@cratis/fundamentals';
import { useParams } from 'react-router-dom';
import { VehicleDetails } from './Details';

export const VehiclePage = () => {
    const params = useParams();
    const vehicleId = params.vehicleId && Guid.isGuid(params.vehicleId) ? Guid.parse(params.vehicleId) : undefined;
    const [vehicle] = VehicleDetails.when(vehicleId !== undefined).use({ vehicleId: vehicleId! });

    if (vehicleId === undefined) return <PageNotFound />;
    // then branch on the result in the result-state order
};
```

- Route parameters are strings typed by the user as much as by links. Check and convert them to the type the query argument declares; `Guid.parse` throws on a malformed value, hence the `Guid.isGuid` check. `VehicleDetails` is an illustrative query taking a `Guid`.
- Gate with `when` while the parameter is absent or invalid, and keep the hook call unconditional (see Conditional query in [Query hooks](typescript-queries.md)).
- Straight after a create, the record's first result can be empty because the read model has not caught up: show it as pending, not as "not found". See `cratis-platform-deliver-slice` (`references/eventual-consistency.md`).
- With a view model, take the parameter through the `params` decorator instead; see `cratis-arc-react-separate-view-model` (where installed).
- Never pass the record itself through navigation state: it is absent when the user enters the URL directly or follows a shared link, and it goes stale. Query by the identity in the URL.

**Edge case: a heavy, rarely visited page.** Load it on demand with React's `lazy` and a `<Suspense>` fallback around the route element. Not for ordinary pages.

## Shell-wide values

For a value many features read and the shell owns (whether the menu is collapsed, the current workspace selection), use one React context provided by the layout. The signed-in user already has one: `useIdentity()`. Never copy query data into a context to share it; each screen calls the query hook. For an observable query, Arc shares the cache entry and the subscription. A snapshot query sends one request per mounted hook, so give that data one owner and pass the result down (see [Query hooks](typescript-queries.md)).

## Avoid

- Repeating the top bar or menu in every page.
- A route per dialog.
- Menu entries built inline in the layout's render, apart from the route list.
- A context that mirrors a read model.
