<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript.md -->
# Arc React binding

Arc React (`@cratis/arc.react`, on top of `@cratis/arc`) is the only frontend binding for generated proxies, whatever language the backend is written in. Import each proxy from the module the proxy generator emitted for its slice; `./proxies` in the examples stands for that module. Every proxy, model, property, role and label in the examples is illustrative; use the application's own.

## Topic references

Read the one that matches the task:

- [Where frontend files go](typescript-structure.md): read when adding a screen, slice or feature, or when a screen grows: placement, screen names, exports, the composition page.
- [Routes, layout and menu](typescript-navigation.md): read when adding a route, the shell, a menu entry or a record screen addressed by URL.
- [Host setup](typescript-host.md): packages, compiler settings, the entry point, provider order, the development proxy, build and lint, startup globals (Polling timing, the snapshot-query HTTP method). [Requests and observable transport](typescript-host-requests.md): request configuration and headers per transport, observable transport. [Slice and application context](typescript-host-context.md).
- [Query hooks](typescript-queries.md): the result-state order, arguments and refresh, `when`, changing arguments and debounced filters, sorting, paging, raw hooks with a deadline, refreshing after a write, Suspense, change streams, one busy flag for several queries and what happens when the live connection drops (change streams, the busy flag and the dropped connection are in [Change streams and live connections](typescript-queries-streams.md)).
- [Commands](typescript-commands.md): executing an action, classifying a refusal (including guarded reads), editing against a baseline, the "save anyway" severity flow, validating without executing, `CommandScope` and commands outside React (the last two are in [CommandScope and commands outside React](typescript-commands-scope.md)).
- [Identity and availability](typescript-identity.md): the current user, typed identity details, role gates, sign-in, sign-out and account switch, sign-out and tenant switching behind Cratis AuthProxy, identity outside React, and availability gates (AuthProxy, identity outside React and availability are in [AuthProxy, identity outside React and availability](typescript-identity-proxy.md)).
- [UI language](typescript-localization.md): read when the screens need more than one language, a language selector, or translated validation text.
- [Instant feedback](typescript-instant-feedback.md): edge case; read only when a gesture (drag, paste, canvas) must show its result before the read model has it.

## Generated metadata

What a generated proxy carries beyond its route and types depends on the backend's generator:

| Backend | Static `part` and `sliceLocation` on proxies | Availability served |
| --- | --- | --- |
| .NET (`.csproj`) | Yes | Yes |
| Elixir (`mix.exs`) | Yes | Yes |
| Node (TypeScript server), Kotlin, Go | No: no `part`, and an empty slice location | No |

Not supported for a Node, Kotlin or Go backend: availability gates and slice locations from proxies. Do instead:

- Leave out `AvailabilityProvider`, `RequireAvailable`, `useIsAvailable`, `useAvailableItems` and `useAvailability`; hide what a caller may not use with `RequireRole`, and handle the server's refusal on the result.
- Declare slice boundaries explicitly: wrap a screen in `Slice` (`module`, `feature`, `slice`, or `location`), wrap a component with `withSliceLocation`, or derive locations from folders with the Arc Vite slice-location plugin. Generated hooks then register in that scope.

Where proxies carry `part`, pass the proxy (class or instance) to an availability gate. A full server part name as a string is only for a part with no proxy in the frontend.

## Import entry points

| Import from | For |
| --- | --- |
| `@cratis/arc.react` | `Arc` (the host) and `ArcContext` (`reconnectQueries`, diagnostics). |
| `@cratis/arc.react/queries` | `QueryBoundary`, `QueryErrorBoundary`, `QueryScope`, `useQueryScope`, `QueryFailed`, `QueryUnauthorized`, the raw query hooks, `clearSuspenseQueryCache`, `clearSuspenseObservableQueryCache`. |
| `@cratis/arc.react/commands` | `CommandScope`, `useCommandScope` and the raw `useCommand`. |
| `@cratis/arc.react/identity` | `useIdentity`, `RequireRole`. |
| `@cratis/arc.react/availability` | `AvailabilityProvider`, `RequireAvailable`, `useIsAvailable`, `useAvailableItems`, `useAvailability`. |
| `@cratis/arc.react/messaging` | `MessengerScope`, `useMessenger`, `useOnMessage`, `useSendMessage`. |
| `@cratis/arc.react/slices` | `useSliceContext`, `Slice`, `withSliceLocation`, `useRegisterSliceLocation`, `SliceLocation`. |
| `@cratis/arc.react/applicationContext` | `useApplicationContext`, `useContributeApplicationContext`, `ApplicationContextContributor`, `useApplicationContextStore`, `useRegisterScope`, `ApplicationContext` (store for use outside React), `sliceMarkerAttributes`, `SliceMarker`. |
| `@cratis/arc.vite/slices` | `SliceLocationPlugin` (build time). |
| `@cratis/arc` | `Globals`, `ObservableQueryTransferMode`. |
| `@cratis/arc/queries` | `QueryTransportMethod`, `QueryHttpMethod`, `lengthBasedQueryHttpMethod`, `resetQueryHttpMethodResolution`, `PollingOptions`. |
| `@cratis/arc/commands` | `CommandResult`. |
| `@cratis/arc/validation` | `ValidationResultSeverity`, `ValidationResult`. |
| `@cratis/arc/availability` | `isNotAvailable`, `isSuspended` for query and command results. |

Generated hooks (`Proxy.use()`, `Proxy.when(...)`, `Command.use()`) need no import beyond the proxy itself.

## Smallest complete binding

```tsx
import { useState } from 'react';
import { AllShipments, DispatchShipment, Shipment } from './proxies';

export function Shipments() {
    const [shipments] = AllShipments.use();
    const [dispatch, setDispatchValues] = DispatchShipment.use();
    const [status, setStatus] = useState('');

    if (!shipments.isReady || (shipments.isPerforming && !shipments.hasData)) return <p>Loading…</p>;
    if (!shipments.isSuccess) return <p>Shipments could not be loaded.</p>;
    if (!shipments.hasData) return <p>No shipments.</p>;

    const send = async (shipment: Shipment) => {
        setDispatchValues({ shipmentId: shipment.id });
        const result = await dispatch.execute();
        setStatus(result.isSuccess ? 'Dispatched.' : 'The shipment could not be dispatched.');
    };

    return <>
        <ul>{shipments.data.map(shipment =>
            <li key={shipment.id.toString()}>{shipment.reference} <button onClick={() => send(shipment)}>Dispatch</button></li>)}
        </ul>
        <p role="status">{status}</p>
    </>;
}
```

`AllShipments` is an observable query, so the list updates itself after the command succeeds; the command does not touch it. A snapshot query would need its `perform()` after success (see Query hooks). The full result-state order is in Query hooks, and refusal classification is in Commands.

## Common mistakes

- Changing a proxy instead of regenerating it: for a configured .NET backend run `dotnet build -c Debug` on the endpoint project after changing a command, read model or query; then type-check the frontend.
- Copying observable results into a second list: render the hook result; it already tracks pushes.
- Treating a resolved execution as success: await it and check `isSuccess`.
