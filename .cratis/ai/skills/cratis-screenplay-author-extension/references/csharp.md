<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/csharp.md -->
# C# extension backend

## Contents

- Setup
- Backend API
- Example
- Common mistakes
- Testing
- Not supported in this SDK

## Setup

- Package `Cratis.Stage.Extensions` from NuGet, namespace `Cratis.Stage.Extensions`. Scaffold with `cratis extension new --backend csharp`.
- The contract declares `backend runtime dotnet <version> assembly "backend/<Name>.dll"`.

## Backend API

- `Extension.Create(name, version)` starts the builder; finish with `.Build()`, which gives an `ExtensionDefinition`.
  - `.Ability(name, EffectClass.Safe|Idempotent|Once, handler, outcomes, contractMajor)`: `handler` is `Func<AbilityContext, Task<AbilityOutcome>>`; `outcomes` is a `string[]` of declared outcome names.
  - `.Trigger(name)`, `.Setting(name, required)`, `.Secret(name, required)`.
  - `.Http(prefix, handler)`: `handler` is `Func<HttpCall, CancellationToken, Task<HttpReply>>`.
- `ExtensionRunner.Run(definition, IPEndPoint.Parse(listen))` serves until cancelled. `ExtensionRunner.Build(definition, address)` returns the `WebApplication` when you host it yourself.
- `AbilityContext`: `Tenant`, `System`, `InvocationId`, `IdempotencyKey`, `Attempt`, `Deadline` (`DateTimeOffset?`), `Causation`, `Traceparent`, `Input` (JSON string), `Host`, `CancellationToken`.
- `AbilityOutcome.Returned(outputJson, outcome)`, `.Accepted()`, `.NotSent(reason)`, `.Failed(reason, effectRuledOut)`. An exception thrown from a handler becomes failed with the effect not ruled out.
- `HostServices` (`call.Host`):
  - `Setting(name)` / `Secret(name)` → `string?`, `null` when not set. Reading a secret through `Setting`, a setting through `Secret`, or an undeclared name throws `HostServiceException`.
  - `Trigger(trigger, payloadJson, deduplicationKey, correlationKey)` → `TriggerResult` (`Status` is `Raised`, `UnknownTrigger`, `NotRouted` or `Refused`; `Detail`; `Raised`). The deduplication key defaults to the invocation's idempotency key.
  - `Answer(outlet, payloadJson, invocationId)` → status string (`Answered`, `UnknownInvocation`, `NotWaiting`, `Forbidden`, `UnknownOutlet`). Omit `invocationId` inside the invocation it answers.
  - `Log(LogLevel, message, attributes)` with `Microsoft.Extensions.Logging.LogLevel`; `Counter(name, value, attributes)`; `Histogram(name, value, unit, attributes)`.
  - Every call takes an optional `CancellationToken`; pass `call.CancellationToken`.
- `HttpCall(Method, Path, Query, Headers, Body, DeliveryId, Attempt)`: `DeliveryId` is the same on every attempt of a stored (POST, PUT, PATCH, DELETE) delivery, so deduplicate on it; `Attempt` starts at 1. Both are empty or zero for a pass-through read. Reply with `new HttpReply(status, body, headers)`.
- `WebhookSignature.Verify(secret, body, signature)` checks an HMAC-SHA256 hex signature (an `sha256=` prefix is accepted). `Verify(secret, body, timestamp, signature, now, tolerance)` also refuses a stale signed timestamp. `Compute(secret, payload)` produces one for tests.

## Example

Names are illustrative.

```csharp
using System;
using System.Net;
using System.Threading.Tasks;
using Cratis.Stage.Extensions;

const string packageVersion = "1.0.0"; // Match the extension package.
var listen = Environment.GetEnvironmentVariable("STAGE_EXTENSION_LISTEN");
if (string.IsNullOrWhiteSpace(listen)) return 2;
var extension = Extension.Create("Echo", packageVersion)
    .Ability("Echo", EffectClass.Safe, call => Task.FromResult(AbilityOutcome.Returned(call.Input)))
    .Build();
await ExtensionRunner.Run(extension, IPEndPoint.Parse(listen));
return 0;
```

## Common mistakes

- Return a named outcome only if the ability declares it.
- Do not report an uncertain external effect as `NotSent`; a failed call does not prove nothing happened.

## Testing

Keep each ability's logic in a plain class that takes the input and setting values, and spec it directly; the handler only reads host services and maps the result to an outcome. Run `bash scripts/test.sh`.

## Not supported in this SDK

Route handlers get no host services, as in every SDK. Otherwise this SDK covers every capability listed in the skill.
