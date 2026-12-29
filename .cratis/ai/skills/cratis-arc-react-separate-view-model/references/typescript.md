<!-- cratis-ai-managed: skills/cratis-arc-react-separate-view-model/references/typescript.md -->
# Arc MVVM in React with TypeScript

## Contents

- Host and build setup
- View model and view
- Observer boundaries
- Queries and commands in a view model
- Props
- Route and query parameters
- Lifecycle and cleanup
- Messaging
- Dialogs
- Identity
- Local storage and navigation
- Application services
- Lint and specs
- Common mistakes

The examples use an illustrative meeting-room slice (`AllRooms`, `ReserveRoom`, `Room`). Replace the names with the application's own and import proxies from the module the generator emitted (`./proxies` below).

## Host and build setup

`tsconfig.json`:

```json
{
    "compilerOptions": {
        "experimentalDecorators": true,
        "emitDecoratorMetadata": true
    }
}
```

`vite.config.ts`:

```ts
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import { EmitMetadataPlugin } from '@cratis/arc.vite';

export default defineConfig({
    plugins: [react(), EmitMetadataPlugin()]
});
```

Entry module:

```tsx
import '@cratis/arc';           // first: loads the reflection polyfill decorator metadata needs
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import { Arc } from '@cratis/arc.react';
import { MVVM } from '@cratis/arc.react.mvvm';
import { App } from './App';

createRoot(document.getElementById('root')!).render(
    <Arc development={import.meta.env.DEV}>
        <MVVM>
            <BrowserRouter>
                <App />
            </BrowserRouter>
        </MVVM>
    </Arc>
);
```

No separate reflection package is needed. `development` defers view-model disposal so React StrictMode's effect replay does not detach a view that stays mounted. Keep an existing router instead of nesting a second one.

To find reads that will not re-render while developing, turn on a MobX diagnostic for the whole app, and remove it again afterwards:

```tsx
<MVVM mobx={{ observableRequiresReaction: true }}>
```

## View model and view

`RoomSearchViewModel.ts`:

```ts
import { Room } from './proxies';

export class RoomSearchViewModel {
    rooms: Room[] = [];
    search = '';

    get matches(): Room[] {
        const term = this.search.trim().toLowerCase();
        return term ? this.rooms.filter(room => room.name.toLowerCase().includes(term)) : this.rooms;
    }

    get hasMatches(): boolean {
        return this.matches.length > 0;
    }

    setSearch(value: string) {
        this.search = value;
    }
}
```

`RoomSearch.tsx`:

```tsx
import { withViewModel } from '@cratis/arc.react.mvvm';
import { RoomSearchViewModel } from './RoomSearchViewModel';

export const RoomSearch = withViewModel(RoomSearchViewModel, ({ viewModel }) => (
    <section>
        <label>
            Search rooms
            <input value={viewModel.search} onChange={event => viewModel.setSearch(event.target.value)} />
        </label>
        {viewModel.hasMatches
            ? <ul>{viewModel.matches.map(room => <li key={room.id.toString()}>{room.name}</li>)}</ul>
            : <p>No rooms match.</p>}
    </section>
));
```

A view model without constructor dependencies needs no decorator. Fields, getters and methods are made observable by the binding.

## Observer boundaries

```tsx
import { observer, withViewModel } from '@cratis/arc.react.mvvm';

// Preferred: the child receives plain values.
const RoomCount = ({ count }: { count: number }) => <span>{count} rooms</span>;

// When a leaf must read the view model itself, give that leaf its own boundary.
const RoomRows = observer(({ viewModel }: { viewModel: RoomSearchViewModel }) => (
    <ul>{viewModel.matches.map(room => <li key={room.id.toString()}>{room.name}</li>)}</ul>
));

export const RoomSearch = withViewModel(RoomSearchViewModel, ({ viewModel }) => (
    <>
        <RoomCount count={viewModel.matches.length} />
        <RoomRows viewModel={viewModel} />
    </>
));
```

Everything the render function reads while it runs is tracked, including values destructured at its top (`const { matches } = viewModel;` inside the render is fine). A child that reads `viewModel.matches` in its own render without a boundary does not re-render when it changes, and neither does a non-observer child that iterates an observable array it was handed; pass `viewModel.matches.slice()` to such a child so the render itself reads every item.

## Queries and commands in a view model

Default for a live collection: the view calls the generated hook, which rebuilds the collection from the server's updates, and hands the data to the view model.

```ts
import { injectable } from 'tsyringe';
import { ReserveRoom, Room } from './proxies';

@injectable()
export class RoomBoardViewModel {
    search = '';
    status = '';

    constructor(private readonly _reserveRoom: ReserveRoom) {}

    filter(rooms: Room[]): Room[] {
        const term = this.search.trim().toLowerCase();
        return term ? rooms.filter(room => room.name.toLowerCase().includes(term)) : rooms;
    }

    async reserve(room: Room, from: Date) {
        this._reserveRoom.roomId = room.id;
        this._reserveRoom.from = from;
        const result = await this._reserveRoom.execute();
        this.status = result.isSuccess ? 'Room reserved.' : 'The room could not be reserved.';
    }
}
```

```tsx
export const RoomBoard = withViewModel(RoomBoardViewModel, ({ viewModel }) => {
    const [rooms] = AllRooms.use();
    if (!rooms.isAuthorized) return <p>No access to rooms.</p>;
    if (!rooms.isValid || rooms.hasExceptions) return <p>Rooms could not be loaded.</p>;
    if (rooms.isPerforming || !rooms.isReady) return <p>Loading rooms…</p>;
    if (!rooms.isSuccess) return <p>Rooms could not be loaded.</p>;
    return <>
        <ul>{viewModel.filter(rooms.data).map(room => (
            <li key={room.id.toString()}>
                {room.name} <button onClick={() => void viewModel.reserve(room, new Date())}>Reserve</button>
            </li>))}
        </ul>
        <p role="status">{viewModel.status}</p>
    </>;
});
```

Injected commands (`execute()`) and injected snapshot queries are safe defaults when no enclosing scope has to track them. Injected commands send the host's header callback (through the global fallback, or the root's request defaults when `Arc` has a `locale`); injected snapshot queries send it only when `Arc` has a `locale`: `const result = await this._roomsOnFloor.perform({ floor });`.

When an enclosing `CommandScope` must track the command, create the command with its generated hook in the view and pass the instance to the view model. The hook sends the host's headers and joins whichever command scope is current, following it when the scope is replaced. For a snapshot query that needs the host's headers, take it from `IQueryProvider`:

```ts
import { injectable } from 'tsyringe';
import { IQueryProvider } from '@cratis/arc/queries';
import { CloseRoom, RoomsOnFloor, Room } from './proxies';

@injectable()
export class RoomEditorViewModel {
    rooms: Room[] = [];
    status = '';
    private readonly _roomsOnFloor: RoomsOnFloor;

    constructor(queryProvider: IQueryProvider) {
        this._roomsOnFloor = queryProvider.get(RoomsOnFloor);   // host microservice, base path, origin and headers
    }

    async load(floor: number) {
        const result = await this._roomsOnFloor.perform({ floor });
        if (result.isSuccess) this.rooms = result.data;
    }

    async close(closeRoom: CloseRoom, room: Room) {
        closeRoom.roomId = room.id;
        const result = await closeRoom.execute();
        this.status = result.isSuccess ? 'Room closed.' : 'The room could not be closed.';
    }
}
```

```tsx
export const RoomEditor = withViewModel(RoomEditorViewModel, ({ viewModel }) => {
    const [closeRoom] = CloseRoom.use();
    return <ul>{viewModel.rooms.map(room => (
        <li key={room.id.toString()}>
            {room.name} <button onClick={() => void viewModel.close(closeRoom, room)}>Close</button>
        </li>))}
    </ul>;
});
```

**Calling a snapshot query repeatedly** (search as you type, a loader that reruns). Default: keep one query instance for the search (here an injected `_roomSearch` snapshot query) and number each attempt, so only the latest attempt may write state:

```ts
private _attempt = 0;

async search(term: string) {
    const attempt = ++this._attempt;
    try {
        const result = await this._roomSearch.perform({ term });
        if (attempt !== this._attempt) return;              // a newer attempt owns the result
        if (result.isSuccess) this.rooms = result.data;
    } catch (error) {
        if ((error as { name?: string })?.name !== 'AbortError') throw error;   // superseded: discard, never show
    }
}
```

- A `perform()` that passes the client checks aborts the previous request **on the same instance** before it sends its own. Two instances never cancel each other.
- The superseded call rejects with `AbortError` instead of returning a result. That is cancellation, not a failure. Cancel yourself with `query.abortController?.abort()`.
- A call stopped in the browser (a generated rule rejects it, or a required argument is missing) sends nothing and aborts nothing, so the earlier request can still arrive. The attempt number is what stops it from overwriting the newer state.
- Avoid a new query instance per keystroke, showing `AbortError` as an error, and comparing the returned data with the typed term instead of the attempt number.
- This applies to snapshot queries. An observable query's `perform()` has no abort; end a subscription with `unsubscribe()`.

Do not register an injected command with an injected `ICommandScope`, or notify an injected `IQueryScope`, from the constructor: the scopes are captured once when the view model is created, and a scope component that mounts together with the view still provides an inert placeholder at that moment. To keep an injected command in the view model, expose it (`constructor(readonly closeRoom: CloseRoom) {}`), then register it from the view against the current scope and remove it on cleanup:

```tsx
import { useEffect } from 'react';
import { useCommandScope } from '@cratis/arc.react/commands';

export const RoomEditor = withViewModel(RoomEditorViewModel, ({ viewModel }) => {
    const commandScope = useCommandScope();
    useEffect(() => {
        commandScope.addCommand(viewModel.closeRoom);
        return () => commandScope.removeCommand(viewModel.closeRoom);
    }, [commandScope, viewModel]);
    // ...
});
```

For a query the enclosing `QueryScope` indicator must cover, call its generated hook in the view (`RoomsOnFloor.use({ floor })`) and hand the data to the view model. An injected command or query that needs headers the host does not supply gets them through `setHttpHeadersCallback(callback)`.

An injected **single-item** observable query can be subscribed directly; release it in `detached()`:

```ts
import { injectable } from 'tsyringe';
import { IViewModelDetached } from '@cratis/arc.react.mvvm';
import { ObservableQuerySubscription } from '@cratis/arc/queries';
import { RoomOccupancy, Occupancy } from './proxies';

@injectable()
export class OccupancyViewModel implements IViewModelDetached {
    occupancy: Occupancy | undefined = undefined;
    private readonly _subscription: ObservableQuerySubscription<Occupancy>;

    constructor(query: RoomOccupancy) {
        this._subscription = query.subscribe(result => {
            if (result.isSuccess) this.occupancy = result.data;
        }, { roomId: 'atrium' });
    }

    detached() { this._subscription.unsubscribe(); }
}
```

Prefer the ordinary `.use()` hook for displaying a collection. A raw subscriber receives the initial snapshot but can then receive `changeSet` with empty `data`; assigning `result.data` loses the list. If presentation logic needs its own ongoing subscription, inject the proxy, subscribe in the constructor for fixed arguments as above, and unsubscribe in `detached()` (there is no `attached()` callback). For a collection, either maintain a snapshot by applying `added`, `replaced` and `removed` and accepting full snapshots when sent, or require full snapshots (`observableQueryTransferMode={ObservableQueryTransferMode.Full}` on `Arc`, enum from `@cratis/arc`, configured application-wide before subscribing).

Raw `subscribe()` with arguments that change or can be rejected:

- **Wait for required arguments.** With a required argument missing (absent, `undefined`, `null` or an empty string), `subscribe()` opens no connection and delivers one result that is ready, valid and successful with the query's empty default data. It looks exactly like "no data". Check the argument yourself before subscribing and show a placeholder until it exists.
- **A rejection ends the subscription.** When a generated client rule rejects the arguments, the callback gets an invalid result and no connection opens. When the server rejects a model-bound observable query, the callback gets one result with `isValid === false` and that subscription ends; it is not a failed connection and it never resumes. Show `validationResults`, then call `subscribe()` again with corrected arguments.
- **Replacing.** `subscribe()` on the same instance disconnects its previous connection, also when the new arguments are rejected. Keep the newest subscription and call its `unsubscribe()` (or the query's `dispose()`) in `detached()`.
- Avoid treating the empty fallback as an empty dataset, and waiting for a rejected subscription to deliver again.

## Props

```tsx
export interface RoomPanelProps { floor: number; }

export const RoomPanel = withViewModel<RoomPanelViewModel, RoomPanelProps>(RoomPanelViewModel, ({ viewModel, props }) => (
    <h2>Floor {props.floor}: {viewModel.title}</h2>
));
```

```ts
import { injectable } from 'tsyringe';
import { props, IHandleProps, IPropsChanged } from '@cratis/arc.react.mvvm';

@injectable()
export class RoomPanelViewModel implements IHandleProps<RoomPanelProps>, IPropsChanged<RoomPanelProps> {
    floor: number;
    selectedRoomId: string | undefined = undefined;

    constructor(@props initial: RoomPanelProps) {       // value at mount only
        this.floor = initial.floor;
    }

    handleProps(next: RoomPanelProps) {                 // on mount and on every deep change
        this.floor = next.floor;
    }

    propsChanged(next: RoomPanelProps, previous: RoomPanelProps) {   // after commit, not on mount
        if (next.floor !== previous.floor) this.selectedRoomId = undefined;
    }
}
```

Use one mechanism per need: `@props` for values fixed at mount, `handleProps` to mirror changing props, `propsChanged` when the previous value matters. `handleProps` compares by deep equality: an inline callback prop counts as a change on every render, while a new `Date` counts only when its time differs; `propsChanged` compares each value by identity and catches both.

## Route and query parameters

```ts
import { injectable } from 'tsyringe';
import { field } from '@cratis/fundamentals';
import { params, queryParams, IHandleParams } from '@cratis/arc.react.mvvm';

class RoomRoute {
    @field(String) floor!: string;          // URL values arrive as strings
}

class RoomFilter {
    @field(String) term!: string;
}

@injectable()
export class RoomsOnFloorViewModel implements IHandleParams<RoomRoute> {
    floor?: number;
    term: string;

    constructor(@params route: RoomRoute, @queryParams filter: RoomFilter) {
        this.floor = toFloor(route.floor);
        this.term = filter.term ?? '';
    }

    handleParams(route: RoomRoute) { this.floor = toFloor(route.floor); }
}

function toFloor(value: string | undefined): number | undefined {
    const floor = Number(value);
    return value !== undefined && Number.isInteger(floor) ? floor : undefined;
}
```

Route and query-string values are always strings: `@field(Number)` does not parse `'2'` into `2`, so declare them as `String`, then parse and validate them yourself on mount and on every route change. Typed conversion happens only for types with a registered converter, such as `Guid` and `Date`. The constructor values are the values at mount. Implement `IHandleParams` when the same mounted view serves several route keys. `handleQueryParams` runs only at creation, so to follow query-string changes remount the bound view on the query string, or pass the values as props from a parent and mirror them in `handleProps`:

```tsx
import { useLocation } from 'react-router-dom';

export const RoomsOnFloorPage = () => <RoomsOnFloor key={useLocation().search} />;
```

## Lifecycle and cleanup

```ts
import { IViewModelDetached } from '@cratis/arc.react.mvvm';

export class ClockViewModel implements IViewModelDetached {
    now = new Date();
    private readonly _timer = setInterval(() => { this.now = new Date(); }, 1000);

    detached() {
        clearInterval(this._timer);
    }
}
```

## Messaging

`RoomSelected.ts` (one definition, imported by both sides):

```ts
export class RoomSelected {
    constructor(readonly roomId: string) {}
}
```

```ts
import { injectable } from 'tsyringe';
import { Subscription } from 'rxjs';
import { IViewModelDetached } from '@cratis/arc.react.mvvm';
import { IMessenger } from '@cratis/arc.react.mvvm/messaging';
import { RoomSelected } from './RoomSelected';

@injectable()
export class RoomListViewModel {
    constructor(private readonly _messenger: IMessenger) {}
    select(roomId: string) { this._messenger.publish(new RoomSelected(roomId)); }
}

@injectable()
export class RoomDetailsViewModel implements IViewModelDetached {
    roomId: string | undefined = undefined;
    private readonly _subscription: Subscription;

    constructor(messenger: IMessenger) {
        this._subscription = messenger.subscribe(RoomSelected, message => { this.roomId = message.roomId; });
    }

    detached() { this._subscription.unsubscribe(); }
}
```

Scope the conversation and use it from function components:

```tsx
import { MessengerScope, useOnMessage, useSendMessage } from '@cratis/arc.react/messaging';

<MessengerScope>
    <RoomList />
    <RoomDetails />
</MessengerScope>

function RoomHighlighter() {
    const [roomId, setRoomId] = useState<string>();
    useOnMessage(RoomSelected, message => setRoomId(message.roomId));
    return <span>{roomId}</span>;
}

function ClearSelection() {
    const send = useSendMessage();
    return <button onClick={() => send(new RoomSelected(''))}>Clear</button>;
}
```

`<MessengerScope bubbleToParent>` also delivers to the parent scope; `trickleDownToChildren={false}` stops delivery into nested scopes. `useOnMessage` unsubscribes on unmount and takes an optional third argument that filters messages.

## Dialogs

Request, dialog component, view model and hosting view:

```tsx
// RenameRoomDialog.tsx
import { useState } from 'react';
import { DialogButtons, DialogResult, useDialogContext } from '@cratis/arc.react/dialogs';
import { Dialog } from '@cratis/components/Dialogs';
import { TextInput } from '@cratis/components/Common';

export class RenameRoomRequest {
    constructor(readonly currentName: string) {}
}

export function RenameRoomDialog({ currentName }: RenameRoomRequest) {
    const { closeDialog } = useDialogContext<RenameRoomRequest, string>();
    const [name, setName] = useState(currentName);
    return (
        <Dialog title="Rename room" buttons={DialogButtons.OkCancel} isValid={name.trim().length > 0}
            onConfirm={() => closeDialog(DialogResult.Ok, name.trim())}
            onCancel={() => closeDialog(DialogResult.Cancelled)}>
            <TextInput aria-label="Room name" value={name} onChange={setName} />
        </Dialog>
    );
}
```

```ts
// RoomViewModel.ts
import { injectable } from 'tsyringe';
import { CloseBusyIndicatorDialog, DialogButtons, DialogResult, ShowBusyIndicatorDialog } from '@cratis/arc.react/dialogs';
import { IDialogs } from '@cratis/arc.react.mvvm/dialogs';
import { RemoveRoom } from './proxies';
import { RenameRoomRequest } from './RenameRoomDialog';

@injectable()
export class RoomViewModel {
    name = 'Atrium';

    constructor(private readonly _dialogs: IDialogs, private readonly _removeRoom: RemoveRoom) {}

    async rename() {
        const [result, newName] = await this._dialogs.show<RenameRoomRequest, string>(new RenameRoomRequest(this.name));
        if (result === DialogResult.Ok && newName !== undefined) this.name = newName;
    }

    async remove(showBusy: ShowBusyIndicatorDialog, closeBusy: CloseBusyIndicatorDialog) {
        const answer = await this._dialogs.showConfirmation('Remove room', `Remove ${this.name}?`, DialogButtons.YesNo);
        if (answer !== DialogResult.Yes) return;

        void showBusy();                 // resolves only when closed: never await it
        try {
            await this._removeRoom.execute();
        } finally {
            closeBusy();
        }
    }
}
```

```tsx
// RoomView.tsx
import { withViewModel } from '@cratis/arc.react.mvvm';
import { useBusyIndicator } from '@cratis/arc.react/dialogs';
import { useDialog } from '@cratis/arc.react.mvvm/dialogs';

export const RoomView = withViewModel(RoomViewModel, ({ viewModel }) => {
    const [RenameRoom] = useDialog<RenameRoomRequest, string>(RenameRoomRequest, RenameRoomDialog);
    const [showBusy, closeBusy] = useBusyIndicator('Removing', 'Removing the room…');
    return <>
        <h2>{viewModel.name}</h2>
        <button onClick={() => void viewModel.rename()}>Rename</button>
        <button onClick={() => void viewModel.remove(showBusy, closeBusy)}>Remove</button>
        <RenameRoom />
    </>;
});
```

The wrapper must be rendered before the view model sends the request. `showConfirmation` and the busy indicator use the dialog components the host registered (`cratis-components-coordinate-feedback` skill). Do not use `IDialogs.showBusyIndicator(...)` for work that finishes: its `close()` settles the pending request but leaves the host's busy dialog open. Take the busy indicator from the view's `useBusyIndicator` hook as above and close it in `finally`.

When the user's click opens a command dialog and the view model plays no part in the outcome, call `useDialog(CommandDialogComponent)` from `@cratis/arc.react/dialogs` in the view itself (it returns the wrapper, a show function and the dialog context) instead of routing the request through `IDialogs`.

A dialog with behaviour of its own gets a view model that injects the dialog context:

```ts
import { injectable } from 'tsyringe';
import { DialogContextContent, DialogResult } from '@cratis/arc.react/dialogs';

@injectable()
export class RenameRoomDialogViewModel {
    name: string;

    constructor(private readonly _dialog: DialogContextContent<RenameRoomRequest, string>) {
        this.name = _dialog.request.currentName;
    }

    confirm() { this._dialog.closeDialog(DialogResult.Ok, this.name); }
    cancel() { this._dialog.closeDialog(DialogResult.Cancelled); }
}
```

## Identity

```ts
import { injectable } from 'tsyringe';
import { IIdentityProvider } from '@cratis/arc/identity';
import { StaffDetails } from './StaffDetails';     // class with @field-decorated properties

@injectable()
export class GreetingViewModel {
    greeting = '';

    constructor(private readonly _identityProvider: IIdentityProvider) {}

    async load() {
        const identity = await this._identityProvider.getCurrent(StaffDetails);
        this.greeting = identity.isSet ? `Hello ${identity.name}` : 'Not signed in';
    }
}
```

Pass the details class to have the details deserialized; a type argument alone only describes the shape.

## Local storage and navigation

```ts
import { injectable } from 'tsyringe';
import { ILocalStorage, INavigation } from '@cratis/arc.react.mvvm/browser';

@injectable()
export class PreferencesViewModel {
    compact: boolean;

    constructor(private readonly _storage: ILocalStorage, navigation: INavigation) {
        this.compact = _storage.getItem('rooms.compact') === 'true';
        navigation.onUrlChanged((url, previousUrl) => console.debug('Moved from', previousUrl, 'to', url));
    }

    setCompact(value: boolean) {
        this.compact = value;
        this._storage.setItem('rooms.compact', String(value));
    }
}
```

`onUrlChanged` fires on every DOM change while the URL differs from the URL at startup, always reports that startup URL as `previousUrl`, and cannot be unsubscribed; keep the callback idempotent, or use the router's location in the view for exact navigation tracking.

## Application services

```ts
import { container, inject, injectable } from 'tsyringe';
import { Constructor } from '@cratis/fundamentals';

export abstract class IClock { abstract now(): Date; }      // abstract class as runtime token
container.registerInstance(IClock as Constructor<IClock>, { now: () => new Date() });

export const FloorPlanToken = Symbol('FloorPlan');           // token for a non-class value
container.registerInstance(FloorPlanToken, floorPlan);

@injectable()
export class ScheduleViewModel {
    constructor(private readonly _clock: IClock, @inject(FloorPlanToken) private readonly _plan: FloorPlan) {}
}
```

Register before the first bound view mounts.

## Lint and specs

`eslint.config.mjs`, composed on the Cratis consumer config (or the project's own base config):

```js
import cratis from '@cratis/eslint-config';
import arc from '@cratis/eslint-plugin-arc';

export default [...cratis.configs.consumer, ...arc.configs.recommended];
```

The recommended config skips recognized generated `.ts` proxy files and enables both rules as errors for `.ts` and `.tsx` files. A proxy is recognized by the generated marker in its first four lines; one whose marker sits further down, or a generated `.tsx` file, is linted like hand-written code. Keep `no-hooks-in-view-model` at its defaults; they flag a bare call whose name matches `^use[A-Z]` inside a class whose name ends with `ViewModel`. The rule goes by name only, so a member call such as `React.useState()` is missed.

The rule reports a call when all of these hold:

- The call is a bare name, such as `useState(...)`. A member call, such as `this.useDefaults()` or `AllRooms.use()`, is never reported, so keep generated query hooks in the view by review.
- The name matches `hookPattern` or is listed in `additionalHooks`.
- The nearest enclosing class is a view model: a named class whose name ends with `classSuffix`. Calls nested in callbacks inside that class count. When the nearest class has no name of its own, or its name does not end with `classSuffix`, the call is not checked, even inside a view model; a nested class whose name does end with `classSuffix` is checked.

| Option | Default | Set it when |
| --- | --- | --- |
| `additionalHooks` | none | A view model must also not call some functions whose names do not look like hooks, for example a project helper that wraps one. Exact names, forbidden in addition to the pattern. |
| `classSuffix` | `ViewModel` | The project names its view models with another suffix. Case-sensitive; one suffix per rule entry. |
| `hookPattern` | `^use[A-Z]` | The project's hooks follow another naming scheme. A regular expression as a string, matched against the called name; a nonempty string replaces the default; an empty string leaves the default in place. |

A custom `hookPattern` is not anchored for you. To keep the default match and add to it, keep the `^` anchor, for example `^(?:use[A-Z]|projectHook$)`; without the anchor, `use[A-Z]` also matches unrelated names such as `reuseCache`.

Options not given keep their defaults. Add the entry after the recommended config, with the same `files`:

```js
export default [
    ...cratis.configs.consumer,
    ...arc.configs.recommended,
    {
        files: ['**/*.ts', '**/*.tsx'],
        rules: {
            '@cratis/arc/no-hooks-in-view-model': ['error', { additionalHooks: ['injectQuery'] }]
        }
    }
];
```

Do not switch the rule off for a file to let a hook through; inject the collaborator or call the hook in the bound view.

Specify a view model as a plain class: construct it with fakes for its constructor parameters, call its methods and assert its fields and getters. No React, container or MobX setup is needed; see `cratis-specifications-test-typescript-behavior` for the spec style.

## Common mistakes

- Calling a React hook in the view model: inject a proxy or call the hook in the bound view.
- Forgetting subscription cleanup: retain the handle and unsubscribe in `detached()`.
- Returning a fresh view model on render: let `withViewModel` create and observe it.
