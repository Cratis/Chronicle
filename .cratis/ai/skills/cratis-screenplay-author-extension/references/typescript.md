<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/typescript.md -->
# TypeScript extension backend

## Contents

- Setup
- Backend API
- Example
- Testing
- Not supported in this SDK

This covers a Node.js backend. Frontend components use the Scene helpers described in the skill, whatever the backend language.

## Setup

- Package `@cratis/stage-extensions` (ES module). It is not on npm: the scaffold's scripts build it from a local clone of the Stage repository named by `CRATIS_STAGE_SDK` and point the dependency at that build. Do not commit that local-path edit.
- Scaffold with `cratis extension new --backend typescript`. The build bundles the backend into one file, and the contract declares `backend runtime node <version> assembly "backend/index.js"`.

## Backend API

- `Extension.create(name, version)` returns a chainable builder:
  - `.ability(name, 'safe' | 'idempotent' | 'once', handler, { outcomes, contractMajor })`: `handler` is `(call: AbilityContext) => AbilityOutcome | Promise<AbilityOutcome>`.
  - `.trigger(name)`, `.setting(name, required)`, `.secret(name, required)`.
  - `.http(prefix, handler)`: `handler` is `(call: HttpCall) => HttpReply | Promise<HttpReply>`.
  - `await .listen(address)` binds and serves, resolving to `{ server, port }`. `.createServer()` returns the gRPC server when you bind it yourself.
- `AbilityContext`: `tenant`, `system`, `invocationId`, `idempotencyKey`, `attempt`, `deadline` (`Date`, optional), `causation`, `traceparent`, `input` (JSON string), `host`.
- `outcome.returned(outputJson, outcomeName)`, `outcome.accepted()`, `outcome.notSent(reason)`, `outcome.failed(reason, effectRuledOut)`. A thrown error becomes failed with the effect not ruled out.
- `HostServices` (`call.host`):
  - `setting(name)` / `secret(name)` → `string | undefined` when not set. Reading a secret through `setting`, a setting through `secret`, or an undeclared name throws `HostServiceError`.
  - `trigger(trigger, payloadJson, deduplicationKey)` → `TriggerResult` (`status` is `Raised`, `UnknownTrigger`, `NotRouted` or `Refused`; `detail`; `raised`). The key defaults to the invocation's idempotency key.
  - `answer(outlet, payloadJson, invocationId)` → status string (`Answered`, `UnknownInvocation`, `NotWaiting`, `Forbidden`, `UnknownOutlet`).
  - `log(level, message, attributes)` with `'trace' | 'debug' | 'information' | 'warning' | 'error' | 'critical'`; `counter(name, value, attributes)`; `histogram(name, value, unit, attributes)`.
- `HttpCall`: `method`, `path`, `query`, `headers` (`Record<string, string[]>`), `body` (`Buffer`). `HttpReply`: `status`, optional `body` (`Buffer` or string) and `headers`. A thrown error answers `500`.

## Example

Names are illustrative.

```typescript
import { Extension, outcome } from '@cratis/stage-extensions';

const listen = process.env.STAGE_EXTENSION_LISTEN ?? '0.0.0.0:50051';

const extension = Extension.create('ParcelCarrier', '1.0.0')
    .setting('region', true)
    .secret('apiKey', true)
    .ability('BookPickup', 'idempotent', async call => {
        const apiKey = await call.host.secret('apiKey');
        if (!apiKey) return outcome.notSent('No carrier API key is set.');
        // carrier stands for your client of the outside system; pass the idempotency key so a retry cannot book twice.
        const booked = await carrier.tryBook(apiKey, call.input, call.idempotencyKey);
        return booked ? outcome.returned(JSON.stringify({ trackingNumber: booked.id })) : outcome.returned('{}', 'NoCapacity');
    }, { outcomes: ['NoCapacity'] });

const { port } = await extension.listen(listen);
console.log(`ParcelCarrier listening on ${port}`);
```

## Testing

Keep each ability's logic in a plain module that takes the input and setting values, and test it directly with `node --test`; the handler only reads host services and maps the result to an outcome. Run `bash scripts/test.sh`.

## Not supported in this SDK

- Correlation key on `trigger`: a trigger raised from this SDK resumes no waiting workflow run. Use a C# backend when an ability call must resume one. No SDK's HTTP route handler can raise a trigger.
- Webhook signature helper: verify with Node's `crypto.createHmac('sha256', secret)` over the raw body and compare with `crypto.timingSafeEqual`.
- Delivery identity and attempt on `HttpCall`: deduplicate on the provider's own event id from the payload.
