<!-- cratis-ai-managed: skills/cratis-specifications-test-typescript-behavior/references/typescript.md -->
# TypeScript specs: setup, helpers and syntax

## Contents

- Runner setup
- Running in a workspace
- The given helper
- Worked example
- Given context lifetime
- Assertions
- Test doubles
- Fake time
- Arc command decision
- Generated command client validation
- Proxies against a stubbed fetch
- Specs without globals
- Common mistakes and recovery

## Runner setup

There is no standalone Cratis TypeScript Specifications library. Use the package's Vitest project and follow the imports, assertion style, and doubles in its adjacent specs. If the package has no specs, configure the runner, a setup file, and spec type declarations. Names below are illustrative.

The conventional globals-and-Chai runner configuration (`vitest.config.ts`, or one project of a workspace configuration):

```typescript
import { defineConfig } from 'vitest/config';

export default defineConfig({
    test: {
        globals: true,
        include: ['**/for_*/when_*/**/*.ts', '**/for_*/**/when_*.ts'],
        exclude: ['**/given/**', '**/dist/**', '**/node_modules/**'],
        setupFiles: './vitest.setup.ts'
    }
});
```

Keep specs beside their subject. Use `for_<Subject>/when_<behavior>.ts` for one outcome, or `for_<Subject>/when_<behavior>/and_…`, `with_…`, or `without_…` case files for several. Place shared fixtures in `for_<Subject>/given/`; name a context for its state (`a_…` or `an_…`). Follow `specs` and `specs.typescript` for naming.

`globals` only controls whether runner APIs need imports. The owning project's `include` and `exclude` control paths: some projects collect `*.spec.ts`, independently of globals. Add `'**/for_*/when_*/**/*.tsx'` and `'**/for_*/**/when_*.tsx'` only if the project collects those cases. Use the default Node environment for direct logic specs; if a file needs DOM APIs, use `// @vitest-environment jsdom`, or set `environment: 'jsdom'` in a dedicated project. With `isolate: false` and `fileParallelism: false`, files can share a module graph; see Test doubles before mocking imports.

Use the owning integration configuration for cases that require real infrastructure. For example, Arc's Drizzle and MongoDB projects separate `*.integration.ts`, while Chronicle's client uses `*.integration.spec.ts` for kernel-backed cases. Neither suffix is implied by `globals`.

Setup file (`vitest.setup.ts`):

```typescript
import '@cratis/fundamentals/reflection';
import * as chai from 'chai';
import chaiAsPromised from 'chai-as-promised';

chai.should();
chai.use(chaiAsPromised);
```

Load the same metadata support as the application before importing decorated classes. The example uses Fundamentals' reflection entry point; a frontend that loads `reflect-metadata` for generated models should load it here too. Install `sinon-chai` with `chai.use(sinonChai)` only if the specs use `should.have.been.called…` assertions; see Recovery if installing it throws.

Spec type declarations: the specs' `tsconfig` lists `"types": ["node", "vitest/globals", "chai", "sinon"]` and includes a declaration file:

```typescript
import type { Assertion } from 'chai';

declare global {
    interface Object {
        should: Assertion;
    }
}
```

Match the application's decorator compilation. For standard-decorator Arc server code, the test transform must lower standard decorators with define-semantics fields. Add this pre-transform to `plugins` only if that test project does not already compile its standard-decorator `.ts` files correctly. For legacy-decorator projects, do not apply it: use the production transform with `experimentalDecorators: true` and preserve metadata emission if production uses `emitDecoratorMetadata`. Keep the modes separate when a workspace contains both.

```typescript
import { transform } from 'esbuild';

const standardDecorators = {
    name: 'standard-decorators',
    enforce: 'pre' as const,
    async transform(code: string, id: string) {
        const file = id.split('?', 1)[0] ?? id;
        if (!file.endsWith('.ts') || file.includes('/node_modules/')) return;
        return transform(code, { loader: 'ts', sourcefile: file, target: 'es2022', format: 'esm', sourcemap: true,
            tsconfigRaw: { compilerOptions: { useDefineForClassFields: true, experimentalDecorators: false } } });
    }
};
```

Run `yarn vitest run <file-or-folder>` using the owning configuration. In a workspace, select the owning project with `--project <name>` where needed. Confirm the expected cases are listed and pass. If the run is empty, check the configuration and project, the file argument and `include`/`exclude`, and any `-t` name filter independently.

## Running in a workspace

When the owning package has a `test` script, run it from that package's folder: `yarn test`. Read the script first. When it starts Vitest, it applies that package's runner configuration, so its include patterns, environment and setup file are in effect. When it also passes its arguments on to Vitest, as a script ending in `vitest run` does, `yarn test for_ReminderPlanner` focuses the run on one spec folder. A script that starts another runner, or that ends in a fixed file list or a chained command, does not take a Vitest filter: use that runner's own filter syntax, or call Vitest directly with the owning configuration. When the package has no `test` script and the root configuration covers it, run the root runner with a path or project filter instead, from the workspace root: `yarn vitest run <package-folder>`, or `yarn vitest run --project <name>` when the root configuration defines projects. Either way, confirm the run lists a nonzero number of cases.

In a Yarn workspace, the root `package.json` commonly holds the runner commands once, and each package's `test` script forwards to them:

| Root script | Runs | Package script that forwards to it |
| --- | --- | --- |
| `g:test` | Vitest once, in the folder the command was started from | `"test": "yarn g:test"` |
| `g:test:watch` | Vitest in watch mode, in the same folder | `"test:watch": "yarn g:test:watch"` |

```json
{
    "scripts": {
        "g:test": "cd $INIT_CWD && vitest run",
        "g:test:watch": "cd $INIT_CWD && vitest --watch"
    }
}
```

`$INIT_CWD` is the folder the command was started from, so each package runs with its own configuration. If Vitest does not discover a package's configuration by itself, for example when it sits in a subfolder such as `.frontend`, pass `--config` in whichever script launches Vitest, root or package: `vitest run --config .frontend/vite.config.ts`. That path is resolved from the package folder. Use the scripts the workspace already has and add these only when a workspace has none.

- **Whole workspace:** when the root has a `test` script that runs every package's `test` script, use it before finishing, not to prove one new spec.
- **Anti-pattern:** starting Vitest for one package's specs without loading the configuration that owns them. Its include patterns and setup file do not apply, and the run can collect zero cases. From the workspace root this is fine when the root configuration covers the package, or when the package's configuration is passed explicitly: `yarn vitest run --config <package-folder>/.frontend/vite.config.ts`.

For coverage, install the coverage provider package for the runner (`@vitest/coverage-v8` for the `v8` provider), add `--coverage` to the same Vitest invocation that discovers the specs (`yarn test --coverage` when the package script forwards its arguments to Vitest, `yarn vitest run <package-folder> --coverage` from the workspace root otherwise), and keep spec folders, build output and declaration files out of the report. Merge `coverage` into the `test` block of the existing configuration, beside its `include`, `exclude` and other settings; this fragment shows only the added part:

```typescript
test: {
    // existing include, exclude, setupFiles …
    coverage: {
        provider: 'v8',
        exclude: ['**/for_*/**', '**/dist/**', '**/*.d.ts']
    }
}
```

Add the package's other output folders, such as a web root the frontend builds into. `coverage.exclude` only shapes the report. Spec collection is unchanged: `test.include` selects the candidate files and `test.exclude` removes matches from them.

## The given helper

In an Arc Node server package, import the published helper: `import { given } from '@cratis/arc.testing';`. Elsewhere, import the local helper the adjacent specs import. When the package has none, add this plain helper beside the package's sources:

```typescript
export function given<TContext>(contextType: new () => TContext, callback: (context: TContext) => void): () => void {
    return () => callback(new contextType());
}
```

The published helper and most existing local helpers have the suite-aware shape instead: `given(contextType: new (suite: unknown) => TContext, callback: (this: unknown, context: TContext) => void)`, which calls `new contextType(this)` and `callback.call(this, context)`; `TContext` must be an object type. Under Vitest that suite argument is `undefined`; give contexts a parameterless constructor so they work with both shapes.

Use it as the body of a `describe`:

```typescript
describe('when <behavior>', given(a_context, context => {
    beforeEach(() => { /* act */ });
    it('should <observation>', () => { /* one assertion */ });
}));
```

## Worked example

A `ReminderPlanner` sends a reminder through an injected `send` function when a task's due date is less than a day away. Two observations share one context.

```typescript
// for_ReminderPlanner/given/a_reminder_planner.ts
import sinon from 'sinon';
import { ReminderPlanner } from '../../ReminderPlanner.js';

export class a_reminder_planner {
    send = sinon.stub().resolves();
    planner = new ReminderPlanner({ send: this.send });
}
```

```typescript
// for_ReminderPlanner/when_planning/with_a_due_date_inside_the_window.ts
import { given } from '../../../given.js';
import { a_reminder_planner } from '../given/a_reminder_planner.js';

describe('when planning with a due date inside the window', given(a_reminder_planner, context => {
    beforeEach(async () => {
        context.send.resetHistory();
        await context.planner.plan('task-1', new Date('2030-01-02T08:00:00Z'), new Date('2030-01-01T09:00:00Z'));
    });

    it('should send the reminder for the task', () => { context.send.calledWithExactly('task-1').should.be.true; });
    it('should send one reminder', () => { context.send.callCount.should.equal(1); });
}));
```

Run `yarn vitest run <path>/for_ReminderPlanner`. Both tests should be listed by name and pass. If `plan` returns without sending, both should fail. If you remove `resetHistory()` and run both tests in declaration order, the second observes two calls instead of one; running it alone misses that leak. For an empty run or a missing `should` assertion, see Runner setup and Recovery.

## Given context lifetime

Order of events in one spec file:

1. The runner loads the project's setup file.
2. The runner imports the spec file and calls every suite body. Here `given` constructs the context and calls the callback, which registers hooks and tests.
3. The tests run. For each suite, `beforeAll` runs once; each test runs `beforeEach`, the test and `afterEach`; `afterAll` runs last.

The runner has no `before` or `after` hooks, even where a package's declarations borrow Mocha's types and make them type-check: use `beforeAll` and `afterAll`.

| Where the action runs | Choose this when | Obligation |
| --- | --- | --- |
| `beforeEach` (default) | The action is cheap and can be repeated | Clear in the same hook every double an observation counts; the constructor holds only the subject, its doubles and constant inputs |
| `beforeAll` | The context holds something expensive or single-use, such as a scenario that cannot run after disposal | Observations are strictly read-only; release the resource in `afterAll`; never act inside a test |
| A context built per test | Each test needs its own mutable world | Use a plain suite and construct the context class in `beforeEach`, or split the cases into files |

Asynchronous arrangement belongs in a context method (for example `setup()`) awaited in a hook, with a matching release method (`restore()` or `dispose()`) awaited in teardown, because the constructor and the `given` callback run synchronously at collection.

## Assertions

| Intent | Should style |
| --- | --- |
| Equality | `total.value.should.equal(12)` |
| Deep equality | `lines.should.deep.equal([{ sku: 'A-1', quantity: 2 }])` |
| Parsed JSON | `JSON.parse(written).should.deep.equal(JSON.parse(expected))` |
| Boolean | `quote.isFree.should.be.true` |
| Empty, length, containment | `lines.should.be.empty`, `lines.should.have.lengthOf(2)`, `tags.should.contain('urgent')` |
| Type | `error.should.be.instanceOf(RangeError)` |
| Negation | `tags.should.not.contain('archived')` |
| Null or undefined | `(result === undefined).should.equal(true)` |
| Synchronous error | `(() => parseWeight(-1)).should.throw(RangeError)` |
| Rejected promise (promise plugin) | `await loadQuote(-1).should.be.rejectedWith(RangeError)` |
| Fulfilled promise (promise plugin) | `await loadQuote(3).should.be.fulfilled` |
| Call count | `send.callCount.should.equal(1)`, `send.called.should.be.false` |
| Any matching call | `send.calledWith('task-1').should.be.true`; use `calledWithExactly` to disallow extra arguments |
| Arguments at a particular call | `send.firstCall.args.should.deep.equal(['task-1'])`; also `lastCall`, `getCall(n)` (zero-based) |
| Partial argument match | `send.calledWithMatch({ taskId: 'task-1' }).should.be.true` |
| Plugin form (`sinon-chai` only) | `send.should.have.been.calledOnceWithExactly('task-1')` |

`.should` cannot be read from `null` or `undefined`, which is why absent values are compared first. Await promise assertions: otherwise a test may look green even though its assertion has not finished, and Vitest can report an unhandled rejection separately. Assert error types or stable identifiers rather than message text unless the text itself is the contract. If the package uses Chai's `expect`, keep its equivalent chains, for example `expect(lines).to.be.empty`.

## Test doubles

Sinon:

- `sinon.stub()` with `.returns(value)`, `.resolves(value)`, `.rejects(error)`, `.throws(error)`, `.callsFake(fn)`, or `.withArgs(arg).returns(value)` for behavior per argument.
- Use `stub.onCall(n)` for zero-based call-specific behavior, or `onFirstCall()` / `onSecondCall()` / `onThirdCall()`. For example, `load.onFirstCall().rejects(failure).onSecondCall().resolves(quote)`; unspecified calls use the stub's default behavior.
- `sinon.spy()` records calls; `sinon.fake(fn)` records calls of an implementation.
- `sinon.createStubInstance(RateSource)` stubs prototype methods without invoking the constructor. Constructor-assigned fields and function-valued instance fields are not initialized or stubbed; supply needed members explicitly or use a normal instance and stub the specific method.
- `stub.resetHistory()` clears recorded calls and keeps the behavior; call it in `beforeEach` on a shared context. `resetBehavior()` clears configured responses, and `reset()` clears both.
- `sinon.stub(rates, 'current')` or `sinon.spy(rates, 'current')` wraps a real method. To stub a global in `beforeEach`, for example, use `sinon.stub(globalThis, 'fetch').resolves(new Response('ready'))`. Restore methods and globals stubbed this way with `afterEach(() => sinon.restore())`.

Vitest:

- `vi.fn()` with `.mockReturnValue(value)`, `.mockResolvedValue(value)`, `.mockRejectedValue(error)`, or `.mockImplementation(fn)`; use a one-shot form such as `.mockResolvedValueOnce(value)` for a call in a sequence. Recorded calls are in `fn.mock.calls`.
- `vi.spyOn(object, 'method')` wraps a real method; `vi.restoreAllMocks()` in `afterEach` puts originals back.
- `fn.mockClear()` or `vi.clearAllMocks()` clears recorded calls and keeps implementations; `fn.mockReset()` or `vi.resetAllMocks()` also resets implementations to their originals and drops one-shot behavior.
- `vi.stubGlobal('fetch', fakeFetch)` replaces a global; `vi.unstubAllGlobals()` in `afterEach` undoes it.

For a file-scoped module mock, keep file isolation enabled. `vi.mock` is hoisted before imports; if its factory reads shared variables defined in the spec, create them with `vi.hoisted`:

```typescript
const { publish } = vi.hoisted(() => ({ publish: vi.fn() }));
vi.mock('../messaging/publisher.js', () => ({ publish }));
```

To keep the other exports real, use this factory *instead*, with the same hoisted `publish`:

```typescript
vi.mock('../messaging/publisher.js', async importOriginal => ({
    ...await importOriginal<typeof import('../messaging/publisher.js')>(),
    publish
}));
```

File isolation does not isolate tests inside one file. If only one test needs a module replacement, use the non-hoisted `vi.doMock` with a subsequent dynamic import of the subject. Do not statically import the subject for that case:

```typescript
afterEach(() => {
    vi.doUnmock('../messaging/publisher.js');
    vi.resetModules();
});

it('should publish the reminder', async () => {
    vi.resetModules();
    const publish = vi.fn();
    vi.doMock('../messaging/publisher.js', () => ({ publish }));
    const { sendReminder } = await import('../sendReminder.js');

    await sendReminder('task-1');

    expect(publish).toHaveBeenCalledWith('task-1');
});
```

Scope that teardown to the cases that use the per-test mock. `vi.doUnmock` removes the registration for future imports; already imported bindings are not restored. `vi.resetModules` clears cached evaluations so subsequent dynamic imports can reload the subject; it does not clear mock registrations. Neither `vi.restoreAllMocks()` nor clearing a mock's call history unregisters a module mock.

## Fake time

```typescript
let clock: sinon.SinonFakeTimers;
beforeEach(async () => {
    clock = sinon.useFakeTimers();
    search.type('par');
    await clock.tickAsync(300);
});
afterEach(() => clock.restore());
```

Vitest: `vi.useFakeTimers()`, `await vi.advanceTimersByTimeAsync(300)`, then `vi.useRealTimers()` in `afterEach`. Both accept `{ now }` for the starting time and `{ toFake: ['setTimeout', 'clearTimeout'] }` to leave other timer functions real. Use the asynchronous advance so promises settle between timers; install the clock in a hook, never in a context constructor.

## Arc command decision

Call `handle()` with values in its declared parameter order; a direct call does not resolve any arguments.

- **Unmarked preparation:** If `provide()` exists and no handler parameter is marked `provided(Type)`, Arc supplies the prepared value as the first argument, before any injected arguments. Pass that value first in a direct spec.
- **Typed preparation:** With `provided(Type)` markers in `@inject`, Arc matches values by type and passes each at its marked position, interleaved with other arguments. Nothing is prepended. For example, for `@inject(provided(UnitPrice), commandContext(), provided(Discount))`, call `handle(unitPrice, context, discount)` even if `provide()` returns the values in a different order.
- **No preparation:** Pass only the handler's declared parameters, supplying any service or context value explicitly.

The unmarked example multiplies a quantity by the unit price `provide()` would have fetched.

```typescript
// for_PlaceOrder/when_pricing_directly.ts
import { OrderTotal, PlaceOrder, Quantity, UnitPrice } from '../PlaceOrder.js';

describe('when pricing an order directly', () => {
    let total: OrderTotal;

    beforeEach(() => {
        const order = Object.assign(new PlaceOrder(), { quantity: new Quantity(3) });
        total = order.handle(new UnitPrice(4));
    });

    it('should multiply the quantity by the unit price', () => { total.value.should.equal(12); });
});
```

Await `handle()` when it returns a promise. Assert the in-memory `OrderTotal`, not its wire representation. A direct call skips validation, preparation, authorization, service resolution, and response encoding; use `cratis-arc-testing-typescript` to prove that wiring.

## Generated command client validation

A generated command proxy validates in two ways. Pick by whether the spec may reach a server.

| Call | What runs |
| --- | --- |
| `command.validateClientSide()` | Synchronous and never sends a request: the generated rules, then the required-property check. |
| `await command.validate()` | The same two local steps. A blocking local failure returns without a request. Otherwise it POSTs to the command's route with `/validate` appended. |

Use `validateClientSide()` in a spec that must run without a backend. `validate()` and `execute()` send a request for every draft the local rules accept, so they are not network-free.

```typescript
const command = new ReserveMeetingRoom();
command.room = 'Fjord';
command.attendees = 6;
expect(command.validateClientSide().isValid).toBe(true);

command.attendees = 13;

const result = command.validateClientSide();

expect(result.isValid).toBe(false);
expect(result.validationResults.flatMap(_ => _.members)).toContain('attendees');
```

Start from a draft the rules accept, prove it passes, then change exactly one field. Assert the failing member, not only `isValid`: with two fields invalid at once, one rule can pass for another.

What the local result covers:

- **Mirrored rules.** With the default generation setting the proxy carries the backend validator's translatable rules, for example `NotEmpty()` as `notEmpty()` and `LessThanOrEqualTo(12)` as `lessThanOrEqual(12)`. Data-annotation attributes such as `[Required]` (as `notEmpty()`), `[StringLength]`, `[Range]` and `[RegularExpression]` are mirrored the same way. `notEmpty()` rejects `null`, `undefined`, a blank string and an empty array.
- **Required properties.** A non-optional property fails only when it is `null` or `undefined`. An empty string `''` passes this check but can fail a mirrored rule such as `notEmpty()` or `minLength(1)`. A property bound to a route parameter is not checked.
- **Not translated.** `Must`, `MustAsync`, custom validators, conditional rules (`When`, `Unless`), a rule whose severity is computed per request, and any rule that needs a dependency exist only on the server. A project generated with client validation set to `server` carries no generated rules at all.

How the result is shaped:

- **Rules run first.** When a mirrored rule blocks, the result holds only the rule failures; the required-property check has not run. Do not expect `<name> is required` next to a rule failure in the same result.
- **Only blocking results make it invalid.** A rule with warning or information severity leaves `isValid` and `isSuccess` `true` and is still listed in `validationResults`. Assert `isValid` for a refusal and the member for the field; a non-empty `validationResults` alone is not a refusal. Without a declared blocking severity and with default caller options, only `Error` blocks locally. With a declared floor, findings at or above it and `Unknown` block; caller options cannot weaken that floor. `validateClientSide()` lists advisory findings without marking the draft invalid.
- **A draft with nothing to report** returns `CommandResult.empty`.
- **`validate()` merges.** When the request is sent and succeeds, the returned result also lists the local non-blocking results.

Members that do not exist or do something else:

| Tempting | Reality |
| --- | --- |
| `command.isValid`, `command.errors`, `command.validationResults` | None is on the proxy. Read `isValid` and `validationResults` from the returned `CommandResult`; it has no `errors` member. |
| `command.validation.validate(command)` | Runs only the generated rules and returns a `ValidationResult[]`: no required-property check, no severity filtering. `validation` is `undefined` on a proxy without rules. Call `validateClientSide()` instead. |
| `validateClientSide(severity)` | Takes no arguments. Only `execute(allowedSeverity?, ignoreWarnings?)` takes the warning arguments. |
| `query.validateClientSide()`, `query.validate()` | Query proxies have neither. Their local checks run inside `perform` and `subscribe`; see Proxies against a stubbed fetch. |

A passing local result is therefore not proof that the server accepts the command. Prove each server-only rule in a backend spec through the command pipeline (see `cratis-specifications-exercise-backend`). Do not stub `fetch` with a canned failure and call that proof of the rule: it proves only how the caller handles a refusal.

To see which rules a proxy carries, read the generated file; never edit it. How a screen uses the two calls is in `cratis-arc-react-bind-slice`.

## Proxies against a stubbed fetch

Stub `fetch` only to prove what a real proxy sends or how it reads an answer. To prove what a screen does with a result, stub the proxy's `execute`, `perform` or `subscribe` instead (see `cratis-specifications-test-application-ui`); to prove what the server answers, use `cratis-arc-testing-typescript` for an Arc Node server or `cratis-specifications-exercise-backend` for a C# backend.

```typescript
const fetchStub = sinon.stub(globalThis, 'fetch').resolves({ status: 200, json: async () => envelope } as Response);
command.setOrigin('http://localhost');

const result = await command.execute();

fetchStub.should.have.been.calledOnce;
```

Under the node environment there is no document to take the origin from, so set it on the proxy before the call. Set a valid origin in Node before testing the request. Without it, URL construction fails before `fetch`: command calls and observable-query `perform()` reject; snapshot-query `perform()` returns an exception result. Restore the stub in `afterEach`.

What the proxy does before it calls `fetch`:

| Proxy call | Local outcome without a request |
| --- | --- |
| `command.execute()`, `command.validate()` | A blocking rule or a missing required property resolves a validation failure. |
| `query.perform(args)` | A failing generated rule resolves `QueryResult.validationFailed`. A required request parameter that is absent, `null`, `undefined` or `''` resolves an unsuccessful result whose data is the query's default value, and writes a `Warning: Missing (…)` line through `console.log`. |
| `observableQuery.subscribe(callback, args)` | A failing generated rule delivers the validation failure to the callback. A missing required parameter delivers a successful empty result holding the default value. No connection opens in either case. |

Assert `fetchStub.should.not.have.been.called` to prove a local refusal sent nothing.

What the proxy reads from the answer:

- **The body is the result.** The flags (`isSuccess`, `isAuthorized`, `isValid`, `hasExceptions`) and `validationResults` come from the JSON envelope exactly as written. For command calls and query `perform()`, model unauthorized outcomes with a complete result envelope containing `isAuthorized: false` and `isSuccess: false`, not a bare `401` or `403`. Polling subscriptions are different: they recognize those statuses and can synthesize an unauthorized result. Commands special-case `404`, and a `409` carrying a rehearsal mismatch; queries using Auto can retry `405` or `501` with GET.
- **A status code alone models nothing.** A stub answering `401` or `403` with an empty body does not produce an unauthorized result. The body cannot be parsed, so a command resolves a failed result with an exception message and a query resolves an unsuccessful result with its default value. For an unauthorized result, put `isAuthorized: false` and `isSuccess: false` in the envelope. Whether a real server answers `401` or `403` is a server-pipeline fact a stub cannot establish.
- **A rejected `fetch`.** A command resolves `CommandResult.failed` with the error in `exceptionMessages`. A snapshot query's `perform` resolves a result with `hasExceptions` `true` and the default value as data; an abort is rethrown. An observable query's `perform` rejects.
- **Query HTTP method.** A query is sent with `GET` unless the application configures another method or the spec calls `setHttpMethod`. Assert the method only when the spec set it.

What a stubbed `fetch` cannot stand in for:

- **Observable delivery.** `subscribe` receives results over a WebSocket or an event source, not from `fetch`; only the polling transport reads them with `fetch`. Stub `subscribe`, capture its callback and push results through it.
- **The server's decision.** The envelope is the spec's own text. It shows the client handles that shape, not that any command, validator, policy or route produces it.
- **Shared transport state.** A spec that lets a query reach the stub leaves module-level state behind; call `resetSharedMultiplexer()` and `resetQueryHttpMethodResolution()` from `@cratis/arc/queries` in `afterEach`.

## Specs without globals

When the package does not expose global suite functions, import them from the runner. The example uses Vitest matchers; keep the package's assertion style and naming regardless of how the suite functions are bound:

```typescript
import { describe, expect, it, vi } from 'vitest';
class ReminderPlanner {
    constructor(private readonly notifications: { send(id: string): Promise<void> }) {}

    async plan(id: string, due: Date, now: Date): Promise<void> {
        const remaining = due.getTime() - now.getTime();
        if (0 <= remaining && remaining < 86_400_000) await this.notifications.send(id);
    }
}

describe('when planning with a due date inside the window', () => {
    it('should send one reminder for the task', async () => {
        const send = vi.fn().mockResolvedValue(undefined);
        await new ReminderPlanner({ send }).plan('task-1', new Date('2030-01-02T08:00:00Z'), new Date('2030-01-01T09:00:00Z'));
        expect(send).toHaveBeenCalledExactlyOnceWith('task-1');
    });
});
```

Matchers: `toBe`, `toEqual`, `toContainEqual`, `toBeInstanceOf`, `toThrow`, `await expect(promise).rejects.toThrow(RangeError)`, `toHaveBeenCalledTimes(n)`.

## Common mistakes and recovery

| Symptom | Fix |
| --- | --- |
| `Cannot read properties of undefined (reading 'should')` | Compare with `undefined` or `null` and assert the comparison |
| `Property 'should' does not exist` at type check | Add the `should` declaration and the `types` list |
| `before is not defined` or `after is not defined` | Use `beforeAll` and `afterAll` |
| `Reflect.getMetadata is not a function` | Import the metadata polyfill first in the setup file |
| Installing `sinon-chai` throws while setting a property such as `calledWith` | Before `chai.use(sinonChai)`, delete `callCount`, `calledBefore`, `calledAfter`, `calledWith`, `calledOnceWith` and `returned` from `chai.Assertion.prototype`; the runner defines them as getters |
| A module-mock factory fails on a variable declared in the file | Create the variable with `vi.hoisted` |
| A single-use resource fails from the second test on | Create it in `beforeAll`, act there, and dispose it in `afterAll` |
| Hooks or tests in the callback never run | Make the `given` callback synchronous and await inside hooks |
| Decorated fields are missing only in specs | Match the production decorator transform and metadata support; use the pre-transform from Runner setup only for a standard-decorator project that needs it |
