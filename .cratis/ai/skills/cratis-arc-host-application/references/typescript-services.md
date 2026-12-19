<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/typescript-services.md -->
# Services and lifetimes in an Arc TypeScript host

## Contents

- Register
- Inject
- Checks at build
- Scopes and disposal
- Shutdown participants
- Low-level registration

## Register

Arc has its own service registry; it does not integrate with another dependency injection container. Names in the examples are illustrative.

```typescript
import { ArcApplication, serviceToken } from '@cratis/arc.core';

export abstract class Clock { abstract now(): Date; }
export const depotRegion = serviceToken<string>('depot-region');

const builder = ArcApplication.createBuilder();
builder.services.addSingleton(DepotDirectory);                 // self-bound class
builder.services.addSingleton(Clock, SystemClock);             // abstract class token, concrete class
builder.services.addScoped(depotRegion, scope => 'north');     // token with a factory
```

| Registration | Decorator on a discovered class | Lifetime |
| --- | --- | --- |
| `addSingleton(T)` | `@singleton()` | One instance for the application. |
| `addScoped(T)` | `@scoped()` | One per execution scope: an HTTP request, a direct call or an observable subscription. |
| `addTransient(T)` | `@transient()` | A new instance per resolution. |

- The second argument is a concrete class or a factory `(scope) => instance`; the factory may be async and resolves other services with `await scope.resolve(Token)`.
- Use an abstract class as the token for a contract: an interface does not exist at runtime. Use `serviceToken<T>('name')` for a value without a class.
- Register each token once, either on `builder.services` or with a lifetime decorator on a class that `discover` or `add` finds. Register before `build()`.

## Inject

| Where | How |
| --- | --- |
| Command `handle()` or `provide()` | Generated metadata, or `@inject(DepotDirectory, Clock)`: one token per parameter, in order. |
| Query method | Generated metadata, or `service(DepotDirectory)` in the ordered `@query(...)` descriptors. |
| Constructor of a service or validator | `@injectable(Clock)` on the class, or `static inject = [Clock] as const`. |

- `optionalService(Token)` in a command's `@inject(...)` list binds `null` when the token is not registered. It is honoured only for command `handle()` and `provide()` parameters.
- With standard decorators the compiler cannot see parameter types, so generated metadata or explicit token lists are required. The compiler error TS1241 on `@inject(...)` or `@query(...)` means the tokens and the parameters do not match.
- With legacy `experimentalDecorators` and `emitDecoratorMetadata`, a decorated `@inject()` method, `@query()` method or `@injectable()` class infers class-typed parameters. Interfaces, `Object` and erased generics cannot be inferred and fail registration naming the member. An explicit token list always wins.

## Checks at build

`build()` verifies the declared graph before a listener opens, without running any factory. It throws `ServiceDependencyError` for:

| Message starts with | Cause |
| --- | --- |
| `Missing service` | A declared dependency has no registration. |
| `Captive service dependency` | A singleton depends on a scoped or transient service. |
| `Service dependency cycle` | Services depend on each other in a loop. |
| `Duplicate service` | A token is registered twice. |

A dependency that turns out to be missing during an execution is reported on the result with reason `dependencyUnavailable`, not as a rule failure.

## Scopes and disposal

- Arc creates and disposes one scope per HTTP request or direct call, also when the execution is denied or fails.
- Scoped and transient instances made by a factory belong to the scope. Arc calls `Symbol.asyncDispose` or `Symbol.dispose` once, in reverse creation order. A failing disposal turns a successful result into a failure. Disposal does not roll back external effects.
- Singletons are disposed by `await app.dispose()`. A singleton factory receives only an abort `signal`, never a request identity: do not capture request data in a singleton.
- A registered instance, or a factory that returns an object owned elsewhere, stays owned by the caller and is not disposed by Arc.

## Shutdown participants

Edge case, for an integration that runs work Arc does not track (a queue consumer, a background loop):

```typescript
const remove = app.server.services.addShutdownParticipant({
    stop() { /* synchronously refuse new work and request cancellation; keep dependencies open */ },
    async drain() { /* await every operation admitted before stop() */ }
});
```

At shutdown Arc calls every `stop()`, awaits every `drain()`, and only then disposes scopes and singletons. Errors are reported together. Registering after shutdown has started fails. Call `remove()` only when the integration is detached before shutdown.

## Low-level registration

`new ArcServer({ services: [...] })` takes `{ token, lifetime: ServiceLifetime.Scoped, factory }` entries, or `{ token, instance }` for a caller-owned singleton. A factory lists its own `dependencies` and resolves them through its resolver argument. Low-level definitions declare `handlerDependencies` and `validatorDependencies` and resolve with `await currentServices().resolve(token)`. Validator dependencies are constructed before validation, also for the validate-only endpoint; handler dependencies only after validation succeeds. Passing your own `ServiceRegistry` makes you responsible for disposing it and cannot be combined with builder registrations.
