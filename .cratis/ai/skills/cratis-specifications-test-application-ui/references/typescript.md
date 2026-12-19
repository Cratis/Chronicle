<!-- cratis-ai-managed: skills/cratis-specifications-test-application-ui/references/typescript.md -->
# Application UI specs in TypeScript

## Contents

- Packages and imports
- What each spec proves
- Runner and structure
- View-model spec
- Command results
- Query results
- Collaborators of a view model
- Scope operations
- Isolation and reset
- Rendering specs
- Pitfalls
- Not supported in this SDK

## Packages and imports

Use this reference for the React frontend regardless of the backend SDK; a React project selects the TypeScript reference. Arc's React packages give you the result types and collaborators to fake. The runner, the assertion libraries and the `given` helper are the app's own. Names in examples are illustrative: a dialog that schedules maintenance for a machine through a generated `ScheduleMaintenance` command proxy.

| Import | From |
| --- | --- |
| `CommandResult`, `CommandResults` | `@cratis/arc/commands` |
| `QueryResult`, `ObservableQuerySubscription`, `QueryInstanceCache`, `resetSharedMultiplexer`, `resetQueryHttpMethodResolution` | `@cratis/arc/queries` |
| `ValidationResult`, `ValidationResultSeverity`, `ValidationResultReason`, `ValidationResultReasonDetail` | `@cratis/arc/validation` |
| `NotAvailable`, `Suspended`, `isNotAvailable`, `isSuspended`, `Availability` | `@cratis/arc/availability` |
| `Messenger`, `IMessenger` | `@cratis/arc/messaging` |
| `IdentityProvider` (static `clearCache`) | `@cratis/arc/identity` |
| `ArcContext` | `@cratis/arc.react` |
| `ICommandScope`, `CommandScope`, `CommandScopeContext`, `useCommandScope` | `@cratis/arc.react/commands` |
| `IQueryScope`, `QueryScope`, `QueryScopeContext`, `useQueryScope`, `QueryInstanceCacheContext`, `clearSuspenseQueryCache`, `clearSuspenseObservableQueryCache`, `QueryBoundary`, `QueryFailed`, `QueryUnauthorized` | `@cratis/arc.react/queries` |
| `DialogContextContent`, `DialogContext`, `DialogComponentsContext`, `DialogResult`, `DialogButtons` | `@cratis/arc.react/dialogs` |
| `AvailabilityContext` | `@cratis/arc.react/availability` |
| `IdentityProviderContext` | `@cratis/arc.react/identity` |
| `MessengerScope`, `useOnMessage`, `useSendMessage` | `@cratis/arc.react/messaging` |
| `Dialogs`, `IDialogs`, `BusyIndicator` | `@cratis/arc.react.mvvm/dialogs` |
| `Navigation`, `INavigation`, `ILocalStorage` | `@cratis/arc.react.mvvm/browser` |
| `MVVM`, `IHandleProps`, `IHandleParams`, `IHandleQueryParams`, `IPropsChanged`, `IViewModelDetached` | `@cratis/arc.react.mvvm` |

## What each spec proves

Default: a view-model spec with the proxy methods stubbed. Pick another row only for the promise in its second column.

| Spec | Proves | Does not prove |
| --- | --- | --- |
| View model with `execute`, `perform` or `subscribe` stubbed | What the screen keeps, closes, navigates to, publishes or shows for that result | That the server returns that result, that the rule behind a refusal exists, local validation, the request |
| `validateClientSide()` on a real generated proxy | Which drafts are refused before any request | Server-only rules, or how the screen displays the failure |
| Real `execute` against a stubbed `fetch` | Local validation ahead of the request, the request itself, the change-tracking reset | Anything about the server: the envelope is the spec's own text |
| Static markup | The initial app-owned markup | Effects, state updates and event handling, which never run |
| Mounted component under the DOM test environment | Provider-driven gating, routing and the DOM events the component handles | Layout, native Tab order, held keys, and live command-to-row delivery |

Combinations to avoid:

- **A canned refusal as proof of a rule.** A stubbed `execute` or `fetch` that answers "not certified" proves the screen's reaction, not the rule. The rule is proven in a backend spec (`cratis-specifications-exercise-backend`, or `cratis-arc-testing-typescript` for an Arc Node server).
- **`validate()` or an unstubbed `execute()` in a suite with no backend.** Both send a request for every draft the local checks accept.
- **The same case at two layers.** Mount only for what the view-model spec cannot show.
- **A status code as a result.** For command calls and query `perform()`, model unauthorized outcomes with a complete result envelope containing `isAuthorized: false` and `isSuccess: false`, not a bare `401` or `403`. Polling subscriptions are different: they recognize those statuses and can synthesize an unauthorized result. Commands special-case `404`; queries using Auto can retry `405` or `501` with GET. Build the unauthorized result with the envelope helper in Command results.

### Client validation in a UI spec

Use a real proxy and the synchronous call; nothing is stubbed and nothing is sent. This proxy carries a mirrored `notEmpty()` rule for `name`:

```ts
const command = new RegisterInspector();
command.name = 'Kari Nordmann';
command.validateClientSide().isValid.should.be.true;

command.name = '';

const result = command.validateClientSide();
result.isValid.should.be.false;
result.validationResults.flatMap(_ => _.members).should.contain('name');
```

- `validateClientSide()` runs the generated rules, then the required-property check, and returns a `CommandResult` synchronously.
- `await command.validate()` runs the same local steps and returns without a request only when one of them blocks. For a draft they accept, it POSTs to the command's route with `/validate` appended. It is the wrong call for a spec that must pass with no backend.
- The required-property check refuses only `null` and `undefined`. A cleared text field holds `''`, which passes it; `''` is refused only when the proxy carries a mirrored rule such as `notEmpty()`. Spec the cleared field and the never-set field as separate cases when both matter.
- `command.validation.validate(command)` runs the rules alone, without the required-property check. Do not use it in place of `validateClientSide()`.
- Rules that need the server (`Must`, `MustAsync`, `When`, `Unless`, custom validators, anything that reads state) are not on the proxy. For those, the UI spec stubs `execute` to resolve `CommandResult.validationFailed([...])` and proves only what the screen does next.

The result shape, the severity behaviour and the full list of what is mirrored are in `cratis-specifications-test-typescript-behavior`, Generated command client validation.

## Runner and structure

Dev dependencies of the frontend project: `vitest`, `chai`, `chai-as-promised`, `sinon`, `sinon-chai`, typings for the Mocha-style globals (`@types/mocha`), typings for the assertion libraries that do not bundle their own (`@types/chai`, `@types/chai-as-promised`, `@types/sinon`, `@types/sinon-chai`), and a reflect-metadata polyfill (`reflect-metadata` or `@cratis/fundamentals/reflection`). View models carry `tsyringe` decorators, and `tsyringe` throws on import without the polyfill. Mounted specs also need `@testing-library/react`, its peer `@testing-library/dom` (the package manager does not add it for you) and `jsdom`. Use what the app already has.

The frontend's TypeScript configuration includes the spec files in the strict type check, so missing typings fail the build, not only the specs. Installing a typings package for globals is not enough when the configuration does not load it: if the type check cannot find `describe`, `it` or `beforeEach`, name the package in `compilerOptions.types`, as `"types": ["mocha"]`. `"types": ["vitest/globals"]` types the same globals from Vitest itself and needs no `@types/mocha`. Keep the entries the configuration already lists.

Setup file, listed in `test.setupFiles`:

```ts
import 'reflect-metadata';
import * as chai from 'chai';
import * as chaiAsPromised from 'chai-as-promised';
import * as sinonChai from 'sinon-chai';

chai.should();
chai.use(sinonChai.default);
chai.use(chaiAsPromised.default);
```

Only a project with mounted specs adds the Testing Library import and cleanup to the setup file. Leave both out of a suite that runs view-model and static-markup specs in Node:

```ts
import { afterEach } from 'vitest';
import { cleanup } from '@testing-library/react';

afterEach(() => cleanup());
```

Vitest can define its own spy assertions under the same names on the shared chai as getter-only properties, which sinon-chai cannot overwrite. If `chai.use(sinonChai.default)` throws, delete those names first:

```ts
for (const name of ['callCount', 'calledBefore', 'calledAfter', 'calledWith', 'calledOnceWith', 'returned']) {
    delete (chai.Assertion.prototype as unknown as Record<string, unknown>)[name];
}
chai.use(sinonChai.default);
```

Vitest `test` options that Cratis frontends use:

- `globals: true`, so `describe`, `it` and `beforeEach` are globals.
- `include: ['**/for_*/when_*/**/*.{ts,tsx}', '**/for_*/**/when_*.{ts,tsx}']`, with `'**/given/**'` in `exclude`, so the runner finds both forms and does not collect contexts as specs.
- Use the Node environment for view-model and static-markup specs. Mounted specs need jsdom: set `environment: 'jsdom'` for a DOM-only project or add `// @vitest-environment jsdom` at the top of each mounted spec. Keep both discovery globs either way.
- `isolate: false` and `fileParallelism: false`. Spec files share module state, so caches and prototype stubs carry from one file to the next unless you reset them (see Isolation and reset).

Where the runner lives:

- **First frontend spec in a templated app.** The `cratis` template ships no spec runner: no runner packages, no `test` section and no `test` script. With the first frontend spec add the dev dependencies above (typings included; leave out the Testing Library and jsdom packages until there is a mounted spec), the globals typings entry in `compilerOptions.types` of `.frontend/tsconfig.json`, the setup file, a `test` section in the existing Vite configuration under `.frontend/` and a script `"test": "vitest run --config .frontend/vite.config.ts"`. Keep one Vite configuration for build and specs; import `defineConfig` from `vitest/config` in it so `test` is typed.
- **Globs follow the configuration's root.** That configuration sets `root` to `.frontend/`, while specs sit beside the code in the project folder above it. Patterns resolve against that root, so a pattern without `../` only reaches files under `.frontend/`. Prefix each pattern that targets files above it with `../`: `include: ['../**/for_*/when_*/**/*.{ts,tsx}', '../**/for_*/**/when_*.{ts,tsx}']`.
- **Co-located project (backend and frontend in one folder).** Setting `exclude` replaces Vitest's defaults, which keep dependencies and version-control folders out at any depth. Keep those exclusions recursive across the scanned tree and add the project's own: `exclude: ['../**/node_modules/**', '../**/.git/**', '../**/given/**', '../bin/**', '../obj/**', '../wwwroot/**']`. A `'../node_modules/**'` pattern covers only the top-level folder, so `for_*/when_*` files in a nested dependency would be collected. `bin` and `obj` are the backend's build output and `wwwroot` is the served frontend output; none of them holds specs to run.
- **Several applications in one repository (edge case).** The workspace root owns the runner packages, one shared setup file and the shared scripts, for example `"g:test": "cd $INIT_CWD && vitest run --config .frontend/vite.config.ts"`. Each application keeps its own `.frontend/vite.config.ts`, points `test.setupFiles` at the shared setup file and declares `"test": "yarn g:test"`. Do not copy the setup file into each application.

When a component mixes rendering with wiring and you want to specify its initial app-owned markup, consider extracting the rendering. One component binds the queries, commands and dialogs and passes data and callbacks down; the other takes only data and callbacks as props. Render the second one with props in a spec under `for_<Component>/` (see Static markup in [Rendering specs](typescript-rendering.md)); it needs no proxy stubs. A component that already takes only props needs no split, and provider-driven behavior stays in mounted specs.

Under `isolate: false` the spec files in one worker share a module registry. Unless that registry is reset between files, a module evaluated by an earlier file stays cached, so a later file's `vi.mock` of it may not apply and which version a spec gets depends on load order. In such a project do not use `vi.mock` on a module that other spec files import for real. If a project that disables isolation mocks modules, call `vi.resetModules()` in the setup file, which runs before each spec file, so cached modules do not carry across files; spec files then add no `vi.resetModules()` of their own. Register a mock in the setup file only when it is meant to be shared by the whole suite. With Vitest's default isolation each spec file gets its own module registry: keep `vi.mock` local to the file and add no reset.

Run the affected specs with the app's non-watch test command (for Vitest, `vitest run` with the spec path filter). Also run the project's non-fixing lint and type check, for example its `lint:ci` script and `tsc --noEmit -p <spec-tsconfig>` when it has a standalone spec config. Use the workspace check for project references, and ensure it includes the spec files.

Cratis exports no `given` for UI specs. Add one to the app, for example `given.ts` at the frontend root:

```ts
export function given<TContext extends object>(contextType: new (suite: unknown) => TContext, callback: (this: unknown, context: TContext) => void) {
    return function (this: unknown) {
        callback.call(this, new contextType(this));
    };
}
```

The context is built once per `describe`, while the runner collects specs. Every `it` in that suite shares its fields, so register per-test resets with `beforeEach` inside the context's constructor.

Layout: `ScheduleMaintenance/for_ScheduleMaintenanceViewModel/given/a_schedule_maintenance_dialog.ts`, plus one file per situation under `when_submitting/` (`and_the_command_succeeds.ts`, `and_validation_fails.ts`, `and_it_is_clicked_again_while_pending.ts`).

## View-model spec

This is the default path. The view model under test is shown only so the spec reads; how to write one is covered by `cratis-arc-react-separate-view-model`:

```ts
@injectable()
export class ScheduleMaintenanceViewModel {
    errors: string[] = [];
    submissionFailure: 'unauthorized' | 'failed' | undefined;
    isSubmitting = false;

    constructor(
        readonly command: ScheduleMaintenance,
        private readonly _dialog: DialogContextContent<MaintenanceRequest, string>,
        private readonly _messenger: IMessenger) {
    }

    async submit() {
        if (this.isSubmitting) return;
        this.isSubmitting = true;
        this.errors = [];
        this.submissionFailure = undefined;
        try {
            const result = await this.command.execute();
            result
                .onSuccess(() => {
                    this._messenger.publish(new MaintenanceScheduled(this.command.machineId));
                    this._dialog.closeDialog(DialogResult.Ok, result.response);
                })
                .onValidationFailure(failures => this.errors = failures.map(_ => _.message))
                .onUnauthorized(() => this.submissionFailure = 'unauthorized')
                .onException(() => this.submissionFailure = 'failed');
        } catch {
            this.submissionFailure = 'failed';
        } finally {
            this.isSubmitting = false;
        }
    }
}
```

The given context builds the view model with fakes, once per suite:

```ts
import sinon from 'sinon';
import { CommandResult } from '@cratis/arc/commands';
import { Messenger } from '@cratis/arc/messaging';
import { DialogContextContent } from '@cratis/arc.react/dialogs';
import { ScheduleMaintenance } from '../../api/ScheduleMaintenance';
import { ScheduleMaintenanceViewModel } from '../../ScheduleMaintenanceViewModel';

export class a_schedule_maintenance_dialog {
    readonly startsAt = new Date('2030-01-07T06:00:00Z');
    readonly command = new ScheduleMaintenance();
    readonly execute: sinon.SinonStub = sinon.stub(this.command, 'execute');
    readonly closeDialog = sinon.stub();
    readonly messenger = sinon.createStubInstance(Messenger);
    readonly viewModel = new ScheduleMaintenanceViewModel(
        this.command,
        new DialogContextContent({ machineId: 'press-4' }, this.closeDialog),
        this.messenger);

    constructor() {
        beforeEach(() => {
            this.execute.reset();
            this.execute.resolves(CommandResult.empty);
            this.closeDialog.resetHistory();
            this.messenger.publish.resetHistory();
            this.viewModel.errors = [];
            this.viewModel.submissionFailure = undefined;
            this.command.machineId = 'press-4';
            this.command.startsAt = this.startsAt;
        });
    }
}
```

Situations, one file each:

```ts
// when_submitting/and_the_command_succeeds.ts
describe('when submitting and the command succeeds', given(a_schedule_maintenance_dialog, context => {
    beforeEach(async () => {
        context.execute.resolves(commandResult({ response: 'window-17' }, String));
        await context.viewModel.submit();
    });

    it('should close the dialog with the scheduled window', () => context.closeDialog.should.have.been.calledOnceWith(DialogResult.Ok, 'window-17'));
    it('should announce the schedule', () => context.messenger.publish.should.have.been.calledWith(sinon.match.instanceOf(MaintenanceScheduled)));
}));

// when_submitting/and_validation_fails.ts
const tooEarly = new ValidationResult(ValidationResultSeverity.Error, 'Maintenance must start in the future', ['startsAt'], {});

describe('when submitting and validation fails', given(a_schedule_maintenance_dialog, context => {
    beforeEach(async () => {
        context.execute.resolves(CommandResult.validationFailed([tooEarly]));
        await context.viewModel.submit();
    });

    it('should keep the dialog open', () => context.closeDialog.should.not.have.been.called);
    it('should keep the draft', () => context.command.startsAt.should.equal(context.startsAt));
    it('should show the reason', () => context.viewModel.errors.should.deep.equal([tooEarly.message]));
}));

// when_submitting/and_the_command_fails.ts
describe('when submitting and the command fails', given(a_schedule_maintenance_dialog, context => {
    beforeEach(async () => {
        context.execute.resolves(CommandResult.failed(['Request failed']));
        await context.viewModel.submit();
    });

    it('should keep the dialog open', () => context.closeDialog.should.not.have.been.called);
    it('should signal a generic failure', () => (context.viewModel.submissionFailure === 'failed').should.be.true);
}));

// when_submitting/and_execution_rejects.ts
describe('when submitting and execution rejects', given(a_schedule_maintenance_dialog, context => {
    beforeEach(async () => {
        context.execute.onFirstCall().rejects(new Error('Cannot build request headers'));
        await context.viewModel.submit();
    });

    it('should clear the busy state', () => context.viewModel.isSubmitting.should.be.false);
    it('should allow another attempt', async () => {
        await context.viewModel.submit();
        context.closeDialog.should.have.been.calledOnce;
    });
}));

// when_submitting/and_it_is_clicked_again_while_pending.ts
describe('when submitting and it is clicked again while pending', given(a_schedule_maintenance_dialog, context => {
    beforeEach(async () => {
        let complete!: (result: CommandResult) => void;
        context.execute.returns(new Promise(resolve => complete = resolve));
        const first = context.viewModel.submit();
        await context.viewModel.submit();
        complete(CommandResult.empty);
        await first;
    });

    it('should execute once', () => context.execute.should.have.been.calledOnce);
}));
```

Points that matter on this path:

- Construct the view model yourself. In the app, `withViewModel` makes it MobX-observable and calls its lifecycle hooks; neither happens in a spec. Assert on state, and call lifecycle hooks directly (see Collaborators of a view model).
- Stub the proxy instance you pass in. Declare the stub as plain `sinon.SinonStub`; a typed stub rejects a result whose response type differs from the proxy's.
- Assert after the awaited action, one outcome per `it`.

## Command results

`execute` resolves refusals, server result envelopes, a 404 and caught fetch failures as a `CommandResult`. It can reject on errors outside the request catch, such as an origin missing in Node or a headers callback that throws. A screen's other collaborators can also throw. Use resolved results for the ordinary failure paths; if the screen handles a rejection, model that separately and assert that busy state clears and the user can retry.

| Outcome | Build it with |
| --- | --- |
| Success, no response | `CommandResult.empty` (a shared static instance; never mutate it) |
| Success with response | `commandResult({ response }, ResponseType)` |
| Validation failure | `CommandResult.validationFailed([validationResult])`: `isSuccess` and `isValid` false |
| Exceptions | `CommandResult.failed(['message'])`: `isSuccess` false, `hasExceptions` true |
| Unauthorized | `commandResult({ isSuccess: false, isAuthorized: false })` |
| Not available / suspended | the unauthorized envelope plus `authorizationFailureReason: NotAvailable` (or `Suspended`) |
| Missing handler | `commandResult({ isSuccess: false, hasExceptions: true, exceptionMessages: ['No handler'], isMissingHandler: true })` |
| Retryable failure | `commandResult({ isSuccess: false, hasExceptions: true, exceptionMessages: ['Busy'], isRetryable: true })` |
| Error code | add `errorCode: 'maintenance-window-taken'` to a failure envelope |

Only `empty`, `failed` and `validationFailed` ship as factories. Build the rest from an envelope with a small helper in the `given` folder:

```ts
import { Constructor } from '@cratis/fundamentals';
import { CommandResult } from '@cratis/arc/commands';

type CommandEnvelope = ConstructorParameters<typeof CommandResult>[0];

export const commandResult = (overrides: Partial<CommandEnvelope>, responseType: Constructor = Object, isEnumerable = false) =>
    new CommandResult({ ...CommandResult.empty, correlationId: CommandResult.empty.correlationId.toString(), ...overrides }, responseType, isEnumerable);
```

- The constructor takes `(envelope, responseType, isResponseEnumerable)`. Pass the same response type the proxy uses (a primitive such as `String`, or a generated type), and `true` for a list response, so the response is deserialized the way production does it.
- The envelope's `correlationId` must be a string. Spreading `CommandResult.empty` carries a `Guid` object, so override it.
- The client takes flags exactly as given and derives nothing from them. Set `isSuccess: false` whenever you set a failure flag, or `onSuccess` fires.
- `isNotAvailable` and `isSuspended` (getters, also the `isNotAvailable(result)` and `isSuspended(result)` functions) are true only when `isAuthorized` is false and the reason matches.
- Chain callbacks: `onSuccess(response)`, `onFailed(result)`, `onException(messages, stackTrace)`, `onUnauthorized()`, `onNotAvailable()`, `onSuspended()` and `onValidationFailure(results)`. Each one runs only when its flag matches and returns the result. `onUnauthorized` also fires for not-available and suspended results.

`new ValidationResult(severity, message, members, state, reason?, reasonDetail?)`:

- `severity` is a `ValidationResultSeverity`: `Unknown`, `Information`, `Warning` or `Error`.
- `members` names the fields. A command form attributes a result to a field when a member equals the property name exactly (case-sensitive) or is a dotted path that starts with it (`startsAt.Value`).
- `reason` defaults to `ValidationResultReason.Rule`. The others are `ConcurrencyViolation`, `ConstraintViolation`, `ValidatorFailed`, `DependencyUnavailable`, `MalformedRequest` and `FrameworkFailure`. `ValidationResultReasonDetail.Required` marks a missing required value.
- Warning-confirmation flows: `execute(allowedSeverity?, ignoreWarnings?)`. Without a declared blocking severity and with default caller options, only `Error` blocks locally. With a declared floor, findings at or above it and `Unknown` block; caller options cannot weaken that floor. `validateClientSide()` lists advisory findings without marking the draft invalid. Assert that the re-submit passed `ValidationResultSeverity.Warning` or `ignoreWarnings` `true` (`context.execute.secondCall.args`).

What you give up by stubbing `execute`: the real `execute` first runs the command's client rules and required-property checks. If either fails, it returns a validation failure without sending a request; a missing required property gets the message `<name> is required` with the property as its member. On success it also resets the change-tracking baseline (`hasChanges`). To prove either behaviour, keep the real `execute` and stub `fetch` (see Isolation and reset), or call `validateClientSide()`, which returns the client result synchronously. The other command members you can drive or assert are `validate()`, `clear()`, `setInitialValues(values)`, `setInitialValuesFromCurrentValues()`, `revertChanges()`, `hasChanges` and `onPropertyChanged(callback, thisArg)`.

## Query results

| Outcome | Build it with |
| --- | --- |
| Empty / no data | `QueryResult.empty(defaultValue)`: successful, `data` is the default |
| Validation failure | `QueryResult.validationFailed([validationResult], query)`. Pass the generated query instance; it supplies `defaultValue`, `modelType` and `enumerable` |
| Unauthorized | `QueryResult.unauthorized()`: `data` is null |
| Generic failure | `QueryResult.noSuccess` (static): `isSuccess` false, no exceptions |
| Data, paging, exceptions, not available (`authorizationFailureReason`), not ready, retryable (`isRetryable`), error code (`errorCode`) | an envelope (helper below) |

```ts
type QueryEnvelope = ConstructorParameters<typeof QueryResult>[0];

export const queryResult = <T>(overrides: Partial<QueryEnvelope>, modelType: Constructor = Object, enumerable = false) =>
    new QueryResult<T>({
        data: null, isSuccess: true, isAuthorized: true, isValid: true, hasExceptions: false,
        validationResults: [], exceptionMessages: [], exceptionStackTrace: '',
        paging: { page: 0, size: 0, totalItems: 0, totalPages: 0 },
        ...overrides
    }, modelType, enumerable);
```

- The envelope needs `paging`, `validationResults` and `exceptionMessages`; the constructor reads all three. `isReady` defaults to `true`; set it to `false` for the not-ready state.
- `modelType` deserializes `data`. Pass the generated read-model type to match production, or `Object` to keep plain data. `enumerable` is `true` for list queries; empty list data becomes `[]`, otherwise empty data becomes `null`.
- `hasData` is true for a non-empty array or any truthy object. `changeSet` (`added`, `replaced`, `removed`) is populated only when `enumerable` is true and the envelope carries `changeSet`. Include it only if the screen reads it.
- For not available, use `isSuccess: false, isAuthorized: false, authorizationFailureReason: NotAvailable` and check the screen with `isNotAvailable(result)`.

Snapshot query in a view model: `sinon.stub(query, 'perform').resolves(queryResult({ data: [...] }, Machine, true))`.

Observable query in a view model: capture the callback, push results, then prove the view model unsubscribes:

```ts
const machines = new ObserveMachines();
const unsubscribe = sinon.stub();
let deliver!: (result: QueryResult<Machine[]>) => void;
sinon.stub(machines, 'subscribe').callsFake(callback => {
    deliver = callback;
    return { unsubscribe } as unknown as ObservableQuerySubscription<Machine[]>;
});
const viewModel = new MachineBoardViewModel(machines);

deliver(queryResult<Machine[]>({ data: [{ id: 'press-4', status: 'running' }] }, Machine, true));
viewModel.machines.should.have.length(1);
viewModel.detached();
unsubscribe.should.have.been.calledOnce;
```

## Collaborators of a view model

- **Dialog close**: inject `new DialogContextContent(request, closeDialog)` with `closeDialog = sinon.stub()`. Assert `closeDialog` was called with a `DialogResult` (`None`, `Yes`, `No`, `Ok` or `Cancelled`) and, if there is one, the response. `.request` is what the view model reads as input.
- **Dialogs service**: use `sinon.createStubInstance(Dialogs)`. Then `showConfirmation.resolves(DialogResult.Yes)` (its buttons argument is a `DialogButtons`: `Ok`, `OkCancel`, `YesNo` or `YesNoCancel`), `show.resolves([DialogResult.Ok, response])`, and `showBusyIndicator.returns(new BusyIndicator(closeBusy))`. When the busy indicator closes, `closeBusy` receives `DialogResult.None`.
- **Messenger**: use `sinon.createStubInstance(Messenger)` and assert `publish` was called with `sinon.match.instanceOf(MessageType)`. Or use a real `new Messenger()` and `subscribe(MessageType, callback)`, which matches on the message's class.
- **Navigation**: `INavigation` has only `onUrlChanged(callback)`. Use `sinon.createStubInstance(Navigation)`, then invoke `navigation.onUrlChanged.firstCall.args[0](url, previousUrl)` to simulate a URL change.
- **Local storage**: under jsdom, use the real `localStorage` and clear it in `beforeEach`. Under node, pass an object with the `Storage` members the view model calls, for example `{ getItem: sinon.stub().returns('compact'), setItem: sinon.stub() } as unknown as ILocalStorage`.
- **Command and query scopes**: pass an object with the members the view model calls, for example `{ execute: sinon.stub().resolves(new CommandResults(new Map())), hasChanges: true, revertChanges: sinon.stub() } as unknown as ICommandScope`.
- **Props, route params, query params**: pass plain objects (or an instance of the typed params class) where the constructor takes the `@props`, `@params` or `@queryParams` parameter.
- **Lifecycle**: simulate the host by calling `handleProps(props)`, `handleParams(params)`, `handleQueryParams(queryParams)`, `propsChanged(next, previous)` and `detached()` yourself.

## Scope operations

Construct the view model with a fake `ICommandScope` or `IQueryScope` when it just consumes scope state. For scope behavior itself, mount `CommandScope` or `QueryScope`, read the instance with `useCommandScope()` or `useQueryScope()`, and observe the screen or callbacks. Alternatively, supply a fake through the matching context when mounting a consumer.

| Operation or state | What to drive or observe |
| --- | --- |
| `addCommand(command)` / `removeCommand(command)` | Include or exclude a command in the local batch; removal clears its recorded failures. |
| `addQuery(query)` | Register a query used by the scope. The released scope does not rerun queries as a result of this registration. |
| `execute()` | Await a `CommandResults` from the changed local commands run in order; a rejection exits the batch, and the scope clears its performing state in cleanup. |
| `revertChanges()` | Revert local commands and recalculate dirty state without submitting. |
| `hasChanges`, `setHasChanges` | Read or observe the dirty state of local commands. |
| `isPerforming`, `setIsPerforming` | Read or observe a command scope's batch progress or a query scope's local pending work. |
| `validationFailures`, `exceptions` | Read the local failure maps keyed by the command. |
| `hasValidationFailures`, `hasExceptions`, `aggregatedValidationFailures`, `aggregatedExceptions` | Inspect failure presence and flattened lists across local and child scopes. |
| `onBeforeExecute` | Observe the command before each execution. |
| `onSuccess` | Observe the command and successful result. |
| `onFailed` | Observe every unsuccessful resolved command result before any specific failure callback. |
| `onUnauthorized` | Observe a resolved failure that is not authorized. |
| `onValidationFailure` | Observe a resolved failure that is not valid. |
| `onException` | Observe a resolved failure that contains exceptions. |
| `parent`, `addChildScope(scope)` | Inspect or arrange nesting; command execution and reversion do not descend into child scopes. |
| Query `notifyPerformingStarted()` / `notifyPerformingCompleted()` | Pair these notifications in a pending-work fake. `isPerforming` stays true until all local work and child work have completed; the setter reports local transitions. |

For a snapshot query scope, hold two requests pending and complete them separately if the screen relies on overlapping work. A non-suspense observable subscription completes its initial scope work on the first response or teardown, not only when the stream ends.

## Isolation and reset

- Stubs on instances created in a given context: call `reset()` or `resetHistory()` in the context's `beforeEach`. Do not restore these persistent stubs between tests; that reinstates the real method for the rest of the suite.
- Prototype stubs and other per-test replacements: create a dedicated `sinon.createSandbox()` for the suite, use `sandbox.stub(...)` in `beforeEach`, and call `afterEach(() => sandbox.restore())`. Never call global `sinon.restore()` there: it can also restore another suite's collected instance stubs.
- Fake timers: return to real timers in teardown; see `cratis-specifications-test-typescript-behavior` for the Sinon and Vitest recipes.
- Suspense hooks (`useSuspenseQuery`, `useSuspenseObservableQuery`): unmount, then call `clearSuspenseQueryCache()` and `clearSuspenseObservableQueryCache()`. Unmounting alone leaves the module-level caches filled.
- Non-suspense hooks (`useQuery`, `useObservableQuery`): render under `QueryInstanceCacheContext.Provider` with a `new QueryInstanceCache()` per spec. Otherwise one module-level cache keeps instances and results between specs.
- Real transports (only when a spec lets queries reach a stubbed `fetch` or event source): call `resetSharedMultiplexer()` and `resetQueryHttpMethodResolution()` in `afterEach`.
- Real identity fetching: call `IdentityProvider.clearCache()` from `@cratis/arc/identity`, the class, not the React component of the same name.
- Real `execute` against a stubbed `fetch`: `sandbox.stub(globalThis, 'fetch').resolves({ status: 200, json: async () => envelope } as Response)`. Under the node environment, call `command.setOrigin('http://localhost')` first; without an origin, building the URL throws. A 404 or a rejected `fetch` comes back as a `CommandResult.failed` result.

## Rendering specs

Use static markup for an initial app-owned contract. Mount for DOM interactions, routing or provider-driven gating; use `cratis-specifications-observe-ui` for browser-dependent behavior and live delivery. Read [Rendering specs](typescript-rendering.md) for static rendering, providers, hook controls and mounting a `withViewModel` component.

## Pitfalls

- A rejected stub does not model a resolved failure. Keep result flags and rejection recovery in separate cases.
- `sinon.createStubInstance(IDialogs)` and the same call on `IMessenger`, `INavigation`, `ILocalStorage`, `ICommandScope` or `IQueryScope` stubs nothing. These are abstract classes with no runtime methods. Stub the concrete class (`Dialogs`, `Messenger`, `Navigation`) or hand-build an object.
- With a stubbed `execute`, a draft missing required values "succeeds", and `hasChanges` does not reset on success.
- A validation result whose member differs in case or name from the command property shows on no field.
- A hand-built envelope that sets a failure flag but leaves `isSuccess: true` runs `onSuccess`.
- Under `isolate: false`, a prototype stub that is never restored, or a cache that is never cleared, makes later spec files order-dependent.

## Not supported in this SDK

- No Cratis UI test package or harness: there are no fake proxies and no exported `given`. Use the app's `given` helper, sinon and Arc's result types. Do not import `@cratis/arc.testing` into UI specs; it holds the Node server SDK's scenarios.
- No factories for unauthorized, not-available, suspended, missing-handler, retryable or response-carrying command results: build them with the envelope helper in Command results.
- Command-form development warnings cannot be switched off from a spec; the switch is internal. Assert rendered output instead, and stub `console.warn` in that spec if unbound-field warnings are noise.
- No navigate service: `INavigation` only reports URL changes. Inject the app's own navigation function or abstraction into the view model and fake it, or mount under a memory router and assert the location.
- No exported fake observable-query connection: stub `subscribe` as shown in Query results.
