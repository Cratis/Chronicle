<!-- cratis-ai-managed: skills/cratis-arc-authorize-request/references/typescript.md -->
# Authorize an Arc operation on a Node server

## Contents

- Authenticate, then declare admission
- Decide against the requested resource
- Enforce a shared gate
- Guard ongoing delivery
- Trusted server execution
- Not supported in this SDK

## Authenticate, then declare admission

Use `@cratis/arc.core` on the server. Names are illustrative. Configure one trusted identity boundary; for example, with deployment-owned issuer, audience and HTTPS key-set URL:

```ts
import { ArcApplication, authorize, command, jwtBearer } from '@cratis/arc.core';

const bearer = jwtBearer({ issuer, audience, jwksUrl: new URL(keysUrl), algorithms: ['RS256'] });
const builder = ArcApplication.createBuilder({ authentication: [bearer] });

@authorize()
@command()
class AcknowledgeShift {
    handle() { /* record the acknowledgement */ }
}

builder.add(AcknowledgeShift);
const app = await builder.build();
```

If the application uses generated bindings, call `builder.useGeneratedMetadata(metadata)` before adding or discovering artifacts. If the host already authenticates requests, configure `nativePrincipal: true` instead of Arc authentication handlers and supply the verified principal through the adapter's native context. Never trust a raw identity header or display cookie. Exercise the actual route with valid and absent credentials; only the former should reach the handler.

- `@authorize()` requires sign-in. Put it on the command **class**, not `handle`. No declaration alone imposes no sign-in requirement.
- Declare roles as types so they are discoverable: `class Dispatcher extends Role { static description = 'Assigns trucks'; }` or `defineRole('Supervisor', { carries: [Dispatcher] })`, and pass the class or declaration where a name is expected (`@roles(Dispatcher)`). Roles named only in builder `roles` are declared too; `/.cratis/authorization` serves them.
- A role for the organization that owns the solution (its support staff) extends `SystemOwnerRole` or uses `defineSystemOwnerRole('Support', { description: '...' })`. It is assignable only in the system owner tenant and held in every tenant its holder enters; it is not `operatorOnly`.
- `@roles('Dispatcher', 'Supervisor')` is the role gate and accepts either exact role; `@authorize({ roles: ['Dispatcher', 'Supervisor'] })` is equivalent and is the form to use when combining roles with a policy or scheme. Stack `@roles('OnDuty')` to require that role **as well**. A signed-in caller failing either group must be refused.
- `@authorize('ShiftAccess')` and `@authorize({ policy: 'ShiftAccess' })` require sign-in plus the named policy. For a principal-only test register, for example, `builder.addAuthorizationPolicy('ShiftAccess', (p, execution) => execution.tenantId !== undefined && p.roles.includes('Dispatcher'))` before build. Tenant selection alone is not authorization.
- For a route restricted to a credential source, configure `authenticationSchemes: { Workforce: bearer }` and apply `@authorize({ schemes: ['Workforce'], roles: ['Dispatcher'] })`. Schemes in one list are alternatives; roles and policy in the same declaration are additional checks. Unknown policies/schemes and multiple scheme declarations on one effective requirement are configuration errors: an unknown policy or scheme name fails `build()` with `InvalidAuthorizationConfiguration`.
- On a `@readModel()` class, use e.g. `@roles('Dispatcher')` as the baseline. On a `@query()` method, `@authorize()` **replaces** that baseline with any signed-in caller; `@allowAnonymous()` deliberately opens the method. Never stack anonymous and restricted declarations on the same target. Independent filters and definition callbacks still apply.

## Decide against the requested resource

Use a class policy when the decision needs scoped dependencies, the target descriptor or the request input. Policies run before schema parsing, also for malformed requests, so `resource.input` is the raw, untrusted request input: never trust its shape or expect schema coercions; parse it yourself and deny when it does not fit. Here `shiftKey` does that and `shiftAccess` reads authoritative membership (application code):

```ts
class ReadShift {
    async authorize({ principal, target, resource }: AuthorizationPolicyContext) {
        const key = shiftKey(resource.input);
        return target.name === 'ShiftDetails' && key !== undefined &&
            await shiftAccess(principal.id, key, resource.execution.signal);
    }
}
builder.addAuthorizationPolicy('ReadShift', ReadShift);
```

Apply `@authorize('ReadShift')` to the query. Both policy forms return a boolean or promise; fail closed on unreadable or missing state and honor cancellation. For constructor dependencies use `static inject = [ShiftStore]` and register the dependency with `builder.services.addScoped(ShiftStore)`.

For explicitly defined commands/queries, supply `authorization: { authenticated: true }`, `{ anonymous: true }`, or the same `roles`, `policy` and `schemes` fields as needed. `requirements: [{ roles: ['Dispatcher', 'Supervisor'] }, { roles: ['OnDuty'] }]` expresses AND across groups. A definition's separate `authorize: (input, ctx) => !!ctx.principal?.isAuthenticated && canRead(ctx.principal.id, input.shiftId)` runs after schema parsing and before validation, receives the parsed input (it is skipped when parsing fails), and returns a boolean or promise, **not** a result object; prefer it when the decision needs typed input. If a command handler itself must refuse before any effect, `return denied('Shift access required')` produces a denial rather than a validation error.

## Enforce a shared gate

Use scoped authorization filters for a decision shared across operations. Returning nothing continues; return the unauthorized result to stop. `operationName` identifies the declared operation; `command`/`query` is the parsed request, except that authorization filters also run on input that failed parsing, where it is the raw input, so check its shape before relying on it.

```ts
class CommandGate {
    onExecution(c: CommandContext) {
        if (!c.principal?.isAuthenticated) return unauthorizedCommandResult(c);
    }
}
class QueryGate {
    onPerform(c: QueryContext) {
        if (!c.principal?.isAuthenticated) return unauthorizedQueryResult(c);
    }
}
builder.services.addScoped(CommandGate).addScoped(QueryGate);
builder.addAuthorizationCommandFilter(CommandGate).addAuthorizationQueryFilter(QueryGate);
```

Alternatively use discovered classes marked `@authorizationCommandFilter()` or `@authorizationQueryFilter()`. The blanket filters above also deny anonymous operations; explicitly account for any intended exceptions.

To limit a gate to some operations, match `operationName` exactly. It is the declared namespace and the name joined with a dot, skipping an empty part; a model-bound query's name includes its read-model class. Query introspection shows it as `fullyQualifiedName`; command introspection shows `namespace` and `name` separately, so join them. For example, a command without a namespace is `AcknowledgeShift`, and the query `byName` on read model `Item` is `Item.byName`. Deny when `operationName` is absent, as it may be on a manually built context. Never infer the operation from the `command`/`query` input. Register a filter token in one group per operation kind: a token in both the authorization and the pipeline group for commands, or for queries, makes `build()` throw.

## Guard ongoing delivery

Admission at subscription is not a continuing entitlement. Register a scoped service in the server options and include its token in `query.observableEmissionGuards`. For example, with an application lookup that checks the current entitlement for the indicated query and input:

```ts
const token = serviceToken<ObservableEmissionGuard>('shift access');
const options = {
    services: [{ token, lifetime: ServiceLifetime.Scoped, factory: (): ObservableEmissionGuard => ({
        async check({ queryName, input, context, signal }) {
            return context.principal?.isAuthenticated && await stillAllowed(context.principal.id, queryName, input, signal)
                ? ObservableEmissionDecision.Allow : ObservableEmissionDecision.DenyAndTerminate;
        }
    }) }],
    query: { observableEmissionGuards: [token] }
};
```

Guards inspect each rendered result (including current snapshots); `data` and `isFirstEmission` are available. `Suppress` skips delivery without terminating, `DenyAndTerminate` ends it, and the most restrictive decision wins. Revoke access midstream and check that the next result is not delivered.

## Trusted server execution

For a trusted background command use `await app.server.execute(commandInstance, { ...execution, principal: workerPrincipal })` with a server-owned execution context and least-privileged authenticated principal; inspect `isSuccess`. Never elevate an incoming request. For Chronicle reactor **returned** commands, decorate the reactor class with `@executeCommandsAsSystem('ShiftWriter')` from `@cratis/arc.chronicle`; by default returned commands have no principal. This does not grant roles to manual calls or prevent replay. With an Arc-owned client `withChronicle` wires delivery; for a caller-owned client set `reactorResultHandler: reactorCommandResultHandler(() => app.server)` before connecting.

## Not supported in this SDK

- Undeclared-operation fallback: declare each protected operation or install shared gates. Protect direct host routes separately.
- Guest named policy: named policies require sign-in. For a deliberately guest-capable operation use a definition callback that tests guest access explicitly.
- Named schemes on observable queries: use trusted default authentication and an admission rule instead.
- Recorded-state policy/guard base classes: read trusted state in the class policy or emission guard; deny on missing data or lookup failure. No receipt timestamp in the policy execution context: if timing matters, capture it at trusted ingress.
- Automatic row narrowing: add the caller's access predicate to the underlying query before counting, ordering or paging.
- Scope-ceiling declaration: independently require the exact scope from a verified credential as well as product authorization. Approval handoff: delegate to an approval-capable workflow before execution; a role is not approval.
- Resource-free requirement marker: named policies always run before parsing and authorization filters also run on input that failed parsing, so a rule that needs the resource must deny raw input it cannot parse; a malformed request is not evidence the resource would pass.
