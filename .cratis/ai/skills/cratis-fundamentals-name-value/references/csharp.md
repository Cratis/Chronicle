<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/csharp.md -->
# Generating values in C#

## Contents

- Setup
- Make a concept generate its own value
- Generators
- Patterns and check digits
- Generation context
- Generate in a command handler
- Guard a generated append target
- Captures and failures
- Keep a secret off the causation chain
- Specs
- Not supported in this SDK

Names such as `OrderId`, `TicketNumber` and `ApiKey` are illustrative. Declaring a concept, its conversions, serialization, validation and `[PII]` or `[Encrypted]` markings are taught by `cratis-fundamentals-concept`.

## Setup

| Need | Package | Namespace |
| --- | --- | --- |
| `GenerateValue`, `IGeneratable<TSelf>`, `IGeneratableInContext<TSelf>`, `GenerationContext`, `Checksum`, `ValueEncoding` | `Cratis.Fundamentals` | `Cratis.Concepts` |
| `[Command]`, `[GeneratedValue]` | `Cratis.Arc.Core` (brought by `Cratis.Arc` and `Cratis.Arc.Chronicle`) | `Cratis.Arc.Commands.ModelBound` |
| `GeneratedValueFreshness`, `GeneratedValues`, `CommandResult`, `ICommandContextAccessor` | `Cratis.Arc.Core` | `Cratis.Arc.Commands` |
| Freshness guard, `[NotAudited]` | `Cratis.Arc.Chronicle` | `Cratis.Arc.Chronicle.Commands` |
| Scenario pins, clock, tenant, captures | `Cratis.Arc.Testing` | `Cratis.Arc.Testing.Commands` |
| Seeding and asserting events in a scenario | `Cratis.Arc.Chronicle.Testing` | `Cratis.Arc.Chronicle.Testing.Commands` |

Generated parameters need no registration: Arc's source generator registers a factory for each generatable type, with a reflection fallback. The analyzers named below ship with the Arc packages.

## Make a concept generate its own value

The default: an identity concept that creates a random UUID.

```csharp
using Cratis.Chronicle.Events;
using Cratis.Concepts;

public record OrderId(Guid Value) : EventSourceId<Guid>(Value), IGeneratable<OrderId>
{
    public static OrderId New() => new(GenerateValue.Uuid());
}
```

- `IGeneratable<TSelf>` requires `static TSelf New()`. `IGeneratableInContext<TSelf>` requires `static TSelf New(GenerationContext context)`; use it only when the value depends on time or tenant. `TSelf` is the concept itself.
- Implement one contract, not both. When both exist, callers, Arc included, use the context form and never call the plain one; the two do not fall back to each other.
- Generic code calls the contract: `static T Create<T>() where T : IGeneratable<T> => T.New();`.
- A value derived from an input (a name-based UUID, a digest) gets an input-taking factory such as `For(input)` or `From(input)`, never `New()`.
- Placement: a concept only one slice uses stays in that slice's folder and namespace; it need not sit in the slice's main file. Once it is shared (see "Where a shared value lives" in this skill's `SKILL.md`), move it to the lowest level that all its users share. Give a concept its own file named after it, such as `OrderId.cs`; its `ConceptValidator<T>` may share that file.
- Outside a command handler (a reactor, a seeding job) call `OrderId.New()` directly. Inside a model-bound command handler, ask for a generated parameter instead (see Generate in a command handler).

## Generators

All are static methods on `GenerateValue`. Every method except `UuidV5` and `Sha256` uses a cryptographically secure generator. Invalid arguments throw; nothing is clamped or silently changed. There is no seed: tests pin values instead (see Specs).

| Call | Returns | Throws |
| --- | --- | --- |
| `Uuid()` | `Guid`, version 4 | — |
| `UuidV7()`, `UuidV7(context)` | `Guid`, version 7 | context form: `MissingGenerationTime`, `GenerationTimeBeforeUnixEpoch` |
| `UuidV5(@namespace, name)` | `Guid`, version 5, deterministic | `ArgumentNullException`, `InvalidUuidV5Name`; `CryptographicException` where a strict FIPS policy forbids SHA-1 |
| `Ulid()`, `Ulid(context)` | `string`, 26 uppercase characters | as `UuidV7` |
| `TypeId(prefix)`, `TypeId(prefix, context)` | `string`, `prefix_` and 26 lowercase characters; only the suffix for `""` | `InvalidTypeIdPrefix`, plus the context errors |
| `NanoId()`, `NanoId(size)`, `NanoId(size, alphabet)` | `string`; 21 characters of a URL-safe 64-character alphabet unless given | `InvalidNanoIdSize` (outside 1–256), `InvalidNanoIdAlphabet` (not 2–256 distinct printable ASCII) |
| `Bytes(count)`, `Bytes(count, encoding)` | `string`, URL-safe base64 without padding unless given | `InvalidByteCount` (outside 1–512), `UnknownValueEncoding` |
| `Integer(minimum, maximum)` | `long`, both bounds inclusive | `InvalidIntegerRange` |
| `Sha256(value)` | `string`, 64 lowercase hex | `ArgumentNullException`, `InvalidSha256Input` (unpaired surrogate) |
| `Pattern(…)`, `HasValidChecksum(…)` | see Patterns and check digits | |

`ValueEncoding`: `Base64Url` (32 bytes give 43 characters), `Hex` (lowercase; 32 bytes give 64), `Base32` (uppercase `A`–`Z`, `2`–`7`, no padding; 20 bytes give 32).

```csharp
using Cratis.Concepts;

public record InviteCode(string Value) : ConceptAs<string>(Value), IGeneratable<InviteCode>
{
    public static InviteCode New() => new(GenerateValue.NanoId(10, "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"));
}

public record TotpSeed(string Value) : ConceptAs<string>(Value), IGeneratable<TotpSeed>
{
    public static TotpSeed New() => new(GenerateValue.Bytes(20, ValueEncoding.Base32));
}

public record SensorId(Guid Value) : ConceptAs<Guid>(Value)
{
    static readonly Guid Namespace = new("0f3e1d2c-4b5a-4968-8776-a5b4c3d2e1f0");

    public static SensorId For(string serialNumber) =>
        new(GenerateValue.UuidV5(Namespace, serialNumber.Trim().ToUpperInvariant()));
}

public record TokenDigest(string Value) : ConceptAs<string>(Value)
{
    public static TokenDigest From(string token) => new(GenerateValue.Sha256(token));
}
```

- `UuidV5` and `Sha256` encode the text as UTF-8 without normalizing or folding case: canonicalize first, as `SensorId.For` does. Keep a v5 namespace constant forever; changing it changes every derived id.
- A token: generate `GenerateValue.Bytes(32)`, return it once, persist only `TokenDigest.From(token)`, and hash the text exactly as issued, not its decoded bytes. Compare digests with `CryptographicOperations.FixedTimeEquals(Convert.FromHexString(stored.Value), Convert.FromHexString(presented.Value))`, never string equality.
- `Sha256` is unkeyed and fast: use it as a verifier only for server-generated tokens of at least 128 bits, never for passwords, PINs or short codes, and it proves nothing about who produced the content.
- A TOTP seed or signing key must stay recoverable: keep `TotpSeed` in protected storage (a secret store or encrypted storage), never in an event, and never replace it with a digest.
- A concept's `ToString()` prints its raw value, so `$"{apiKey}"` and logging write the secret.
- TypeID prefix: empty, or 1–63 lowercase letters and underscores, starting and ending with a letter.
- `NanoId` with a `null` alphabet uses the default one. Counting bits: 10 characters of a 32-character alphabet carry 50 bits, so `InviteCode` is a code to check for uniqueness, never an identity.

## Patterns and check digits

`Pattern(pattern, checksum)` and `Pattern(pattern, context, checksum)`; `checksum` defaults to `Checksum.None`. The grammar is the skill's pattern language; date segments take the UTC date of `context.Now`. `Checksum` members: `None`, `Luhn` (one digit), `Mod11` (one digit), `Mod97` (two digits).

```csharp
using Cratis.Concepts;

public record TicketNumber(string Value) : ConceptAs<string>(Value), IGeneratableInContext<TicketNumber>
{
    public static TicketNumber New(GenerationContext context) =>
        new(GenerateValue.Pattern("T-{yyyy}-#{6}", context, Checksum.Luhn));

    public bool HasValidCheckDigit => GenerateValue.HasValidChecksum(Value, Checksum.Luhn);
}
```

With a context received in 2026 this yields `T-2026-` followed by six random digits and one Luhn digit computed over every digit before it, the year included.

- Every ASCII digit before the check digits counts, literals and dates included; other characters stay in the value but do not count. `Mod11` never samples a value whose check would be 10.
- `InvalidValuePattern`: bad grammar or a limit exceeded (256 final characters including check digits, 64 repeats per token, or a construction budget); the message carries only an excerpt of the pattern.
- `PatternRequiresGenerationContext`: a date segment used with the overload that has no context.
- `MissingGenerationTime`: the context form with a `default` time, even when the pattern has no date.
- `EmptyPatternSupport`: no string of the pattern can carry a valid check digit.
- `UnknownChecksum`: an undefined `Checksum` value.
- Patterns accept dates before 1970; only UUID v7, ULID and TypeID reject them.
- `HasValidChecksum(value, checksum)` returns `false` for a wrong, truncated, non-digit or non-ASCII suffix and for a `Mod11` check of 10; it throws `ArgumentNullException` for `null` and `UnknownChecksum` for `Checksum.None`.

## Generation context

`GenerationContext` is a `readonly record struct` with `DateTimeOffset Now` and `string Tenant`. `GenerationContext.DefaultTenant` is the default tenant's identifier, the zero UUID as text.

- In an Arc command, Arc builds it: `Now` is the command's received time and `Tenant` its tenant (`TenantId.NotSet` and `TenantId.Default` become `DefaultTenant`, a named tenant its value).
- Elsewhere, build one per operation from the operation's receipt time and pass it to every factory:

```csharp
var context = new GenerationContext(receivedAt, GenerationContext.DefaultTenant);
var ticket = TicketNumber.New(context);
```

- `new GenerationContext()` has a `default` time: every `GenerateValue` method that takes it throws `MissingGenerationTime`; nothing falls back to the current time. An empty tenant string is not the default tenant.
- `UuidV7`, `Ulid`, `TypeId` and date segments read only `Now`. When a value must carry the tenant, read `context.Tenant` in the factory yourself; this is rarely needed, since each tenant already has its own event store namespace.

## Generate in a command handler

Ask for the new value as a `[GeneratedValue]` parameter of a model-bound command's `Handle()`. `CustomerId` here is a plain concept input.

```csharp
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

[Command]
public record PlaceOrder(CustomerId Customer)
{
    public (OrderId, EventForEventSourceId) Handle([GeneratedValue] OrderId orderId) =>
        (orderId, new EventForEventSourceId(orderId, new OrderPlaced(Customer)));
}

[EventType]
public record OrderPlaced(CustomerId Customer);
```

Observable result: the request body and the generated TypeScript proxy contain only `customer`; a successful result's response is the new `OrderId`, and `OrderPlaced` is appended to it. Check the result before using the response. If the proxy still has an `orderId` field, the value was declared as a command property instead.

- The name is the parameter name (`orderId`). Use `[GeneratedValue("orderId")]` only when specs must survive a parameter rename. Names are case-sensitive, non-empty and unique per command (ARC0024).
- Only an instance `Handle()` of a model-bound command qualifies: not `Provide()`, a static method, a read model or a controller action (ARC0023, error).
- The type must be a non-nullable concept implementing `IGeneratable<TSelf>` or `IGeneratableInContext<TSelf>` for itself; a raw `Guid` or a nullable concept fails at handler construction with `InvalidGeneratedValueParameter` (ARC0022, error). A static `New()` without the interface is not enough.
- Arc generates after `Provide()` lets the command continue. A value from `Provide()` or dependency injection never fills a generated parameter (ARC0025 warns); other parameters resolve as usual.
- Authorization and input validation run before generation, so a generated value is never available to them or evidence for them.
- A generated parameter is not a command property, so it never enters the causation chain.
- Each invocation generates a new value: a retry can create a second order. Enforce a client-supplied idempotency key when retries must not repeat the change.
- `OrderId.New()` inside `Handle()` works but cannot be pinned; ARC0028 (info) offers to move it to a parameter. ARC0027 warns when the type implements both contracts.
- An aggregate injected for the command's own event source id is not the generated target's aggregate (ARCCHR0022, warning). To act on the new source, resolve its aggregate explicitly for the generated id.
- `Guid.Empty` and numeric `0` are real event source ids, not absence: `EventSourceId<Guid> typed = Guid.Empty; EventSourceId history = typed;` targets the all-zero history, not `EventSourceId.Unspecified`. Only an empty string converts to `Unspecified`. Reject empty identities where a history is required, use a nullable value for absence, and spec zero-UUID, zero-number and empty-string inputs separately.

## Guard a generated append target

A generated parameter is `GeneratedValueFreshness.Guarded` by default, and `Cratis.Arc.Chronicle` enforces it. Events targeting that id require its whole event source to be empty, regardless of stream or event type. Covered paths: returned events (single, collections, tuples, `EventForEventSourceId`, `EventsWithConcurrencyScopes`), aggregates obtained from `IAggregateRootFactory.Get` for the generated id, and `AddEvent`/`AddEvents`/`AddEventWithNamedTags` or `eventLog.Transactional` appends on the command's unit of work.

- Occupied source: the command fails with one validation result whose `Reason` is `ValidationResultReason.ConcurrencyViolation` (`Cratis.Arc.Validation`) and `ReasonDetail` is `"GeneratedIdentifierCollision"`. `Handle()` is not rerun, nothing is appended, and the message omits the value. Recover with a new invocation, which generates a new value.
- Opt out with `[GeneratedValue(Freshness = GeneratedValueFreshness.Unguarded)]` only when appending to an existing source is intended. It keeps generation, validation and capture.
- A value used only in a response or payload (an API key) adds no guard.
- Non-transactional `eventLog.Append`/`AppendMany` inside `Handle()` bypass the unit of work: they are not guarded and not rolled back. Return events or use `eventLog.Transactional`.
- Supplying another scope for a guarded target (a narrowed scope, a tail revision, `ConcurrencyScope.None`; a whole-source `BeforeFirst` merges) fails with `ConflictingConcurrencyScopes` before anything is appended.
- A custom `IUnitOfWork` that cannot register enrollment contributors makes commands with guarded parameters fail with `FreshIdentifierGuardRequiresEnrollmentContributors`. It must also provide or forward `IsRetryable` and `RetryAfter` when the resolved `IUnitOfWork` declares them; otherwise a temporary refusal is reported as an ordinary failure and compensation does not run.
- Let a rejection from `eventLog.Transactional.AppendMany` escape `Handle()`; catching it can commit earlier events.
- Nested commands: a nested handler's own scope cannot narrow an outer generated id's whole-source guard. Its returned events commit when the outer command's pipeline completes normally, so inspect the nested result and propagate a rejection. An explicit aggregate `Commit()` inside a nested handler is the exception: where permitted it completes the shared transaction at once, and a later outer rejection does not roll those events back. It is refused with `NestedEarlyCompletionUnderReadProtection` when the nested command or its parent enforces read protection. Do not commit an aggregate inside a nested command. `cratis-arc-declare-command`, `references/csharp-chronicle-record.md`, section "Transaction boundary", teaches the boundary.
- Once a guarded target is enrolled, the requirement stays on the unit after that invocation ends, so a later unscoped write to the same source inherits it. A value generated by a finished nested invocation but never targeted adds no requirement.
- The guard stops identity reuse, not duplicates under different ids. Protect a natural key with a Chronicle constraint.

## Captures and failures

`CommandContext.GeneratedValues` lists validated values in resolution order. Each `GeneratedValue` has `Order` (zero-based), `Name`, `Type` (the declared type), `Value` and `Freshness`. `Get<T>(name)` returns the latest capture with that name and type and throws when there is none. In a component without the context argument, inject `ICommandContextAccessor`:

```csharp
var orderId = accessor.Current.GeneratedValues.Get<OrderId>("orderId");
```

`GeneratedValue.ToString()` omits the value. Do not log or trace captures; a captured secret is the secret.

| Failure | When | Outcome |
| --- | --- | --- |
| `GeneratedValueRejected` | A generated or pinned value fails any rule of the concept's validator, at any severity | Exception result (a server fault), not a validation failure; `Failures` holds the rule text apart from the safe message; nothing is captured |
| `InvalidGeneratedValueParameter` | An invalid declaration | Handler construction fails |
| `MissingGeneratedValueFactory` | No source-generated factory and dynamic code is unavailable | Handler construction fails |
| `MissingGenerationTime` | A context-form concept with a `default` received time (a hand-built command context), even if its factory ignores time; Arc never substitutes the current time | The command fails |
| Generated identifier collision | A guarded target already has events | Validation result as in Guard a generated append target |

## Keep a secret off the causation chain

Chronicle records a command's property values in the causation of every event it appends. `[NotAudited]` withholds values; the command name is still recorded.

```csharp
using Cratis.Arc.Chronicle.Commands;
using Cratis.Concepts;

[NotAudited]
public record ApiKey(string Value) : ConceptAs<string>(Value), IGeneratable<ApiKey>
{
    public static ApiKey New() => new(GenerateValue.Bytes(32));
}
```

Every command property of type `ApiKey`, such as one on a command that revokes a key, is now left out of causation.

- Placement: on a concept type (every command property of that type), on a command type (all its values), or on one property. In a positional record write `[property: NotAudited] string Password`; on the positional parameter it works the same.
- `[PII]` values are already withheld. Use `[NotAudited]` for sensitive values that are not personal data.
- Exclusion is not recursive: a marked member inside a nested object or collection is still written in that property's JSON. Mark the containing property, its type or the command.
- It does not touch event payloads, responses or logs. Never put a secret in an event; store a digest such as `TokenDigest` instead.
- Mark before the first append: causation lives in the immutable event log, and a later marking does not remove values already recorded.
- ARCCHR0009 (warning) reports command properties whose names read as secrets (`Password`, `Token`, `ApiKey`, `Credential`, `Pin`, `Cvv` and similar) when neither the property, its positional parameter nor the command is marked `[NotAudited]` or `[PII]`.

## Specs

Pinning, strict scenarios, fixed clock and tenant, nested pins, collisions and causation checks: read [csharp-specs.md](csharp-specs.md) when writing specs for generated values.

## Not supported in this SDK

- `[GeneratedValue]` on a controller action, `Provide()`, a static method or a read model: call the concept's `New()` in the method, or make the command model-bound so specs can pin it.
- A seeded or deterministic random generator: pin the value in specs, or pass a fixed `GenerationContext`, which fixes time but not randomness.
- Gap-free or legal sequence numbers (invoices): no generator allocates them; use an allocator that records every number issued.
- Password hashing: `Sha256` is not one; use a dedicated slow password hash outside Cratis.
- Keyed fingerprints: `Sha256` has no key; use HMAC (`System.Security.Cryptography.HMACSHA256`).
- Tenant-bearing built-in formats: none include the tenant; read `context.Tenant` in your factory.
- Automatic freshness for immediate appends: return events or append through `eventLog.Transactional`.
