<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/typescript.md -->
# Naming and generating values in TypeScript

## Contents

- Setup
- Self-generating concept
- Generate in the handler and return the value
- Specs
- Codes, tokens and digests
- Keep a secret off the causation chain
- Not supported in this SDK

`OrderId`, `PlaceOrder`, `OrderPlaced`, `InviteCode`, `ApiKey` and `RedeemInvite` are illustrative names.

## Setup

- `@cratis/fundamentals` provides `ConceptAs`, `Guid` and `@field`; `@cratis/arc.core` provides `@command()` and `tuple`; `@cratis/arc.chronicle` (enabled with `builder.withChronicle(...)`) provides `eventSourceIdResponse` and `@notAudited()`; `@cratis/arc.chronicle/testing` provides `ChronicleCommandScenario`.
- There is no Cratis generator library for TypeScript. Every strategy draws from Node's `node:crypto` (`randomUUID`, `randomBytes`, `randomInt`, `createHash`), never from `Math.random()`.

## Self-generating concept

The concept owns its strategy through a static `create()`, by convention. Back a UUID identity with `randomUUID()`:

```typescript
import { randomUUID } from 'node:crypto';
import { ConceptAs, Guid } from '@cratis/fundamentals';

export class OrderId extends ConceptAs<Guid> {
    static readonly valueType = Guid;
    static create(): OrderId { return new OrderId(Guid.parse(randomUUID())); }
}
```

- Do not use `Guid.create()` for identities, codes or tokens: it draws from `Math.random()`, so its values are predictable, and its text does not carry the standard version-4 marker.
- `Guid.parse(text)` throws on malformed text; `Guid.isGuid(text)` checks without throwing. Compare with `equals()` or the text, never `===`.
- A caller-chosen reference (the order to cancel) is an ordinary `@field(OrderId)` input, with `@key()` when it selects the event source. Never call `create()` for it.

## Generate in the handler and return the value

There is no generated handler parameter: the command declares no field for the new value, `handle()` calls the factory, and the value goes back as the response. With Chronicle, append to the new identity and return it in one step:

```typescript
import { field } from '@cratis/fundamentals';
import { command, tuple } from '@cratis/arc.core';
import { eventSourceIdResponse } from '@cratis/arc.chronicle';
import { eventType } from '@cratis/chronicle/events';
import { OrderId } from './OrderId.js';

@eventType()
export class OrderPlaced {
    @field(String) customer: string;
    constructor(customer = '') { this.customer = customer; }
}

@command()
export class PlaceOrder {
    @field(String) customer = '';

    handle() {
        const id = OrderId.create();
        return tuple(eventSourceIdResponse(id.toString()), new OrderPlaced(this.customer));
    }
}
```

- `eventSourceIdResponse(text)` takes the identity as a string and becomes the command's response; the generated proxy types the response as a string. Every returned event without its own target is appended to it, overriding any command key. An event wrapped in `eventForEventSourceId(...)` keeps its own event source, so a result that mixes the two writes to several sources.
- Nothing checks automatically that the new source is still empty. When the command must only create, require an empty source explicitly; an occupied source then rejects the command with a concurrency-violation validation result and appends nothing:

```typescript
import { eventsWithConcurrencyScopes } from '@cratis/arc.chronicle';
import { EventSequenceNumber } from '@cratis/chronicle/eventSequences';

handle() {
    const id = OrderId.create().toString();
    return tuple(eventSourceIdResponse(id), eventsWithConcurrencyScopes([new OrderPlaced(this.customer)],
        { [id]: { eventSourceId: true, sequenceNumber: EventSequenceNumber.beforeFirst.value } }));
}
```

- `beforeFirst` means no event may exist for that source; zero is a real position. Leave out stream and event-type narrowing so history in any stream counts. A batch without events appends nothing and checks nothing.
- Keep the command keyless. `@key()`, `getKey()` and `getEventSourceId()` are for caller-chosen references.
- A keyless command that returns only the event appends it to a random UUID the caller never learns.
- In a keyless command, `tuple(id, event)` with a plain `Guid`, string or concept returns an ordinary response and still appends to a random UUID, so the caller gets an identity that matches nothing. The type-checked ESLint rule `arcchr0010` (preset `recommended-type-checked` of `@cratis/eslint-plugin-arc-core`) flags the `Guid` form.
- Without Chronicle, return the concept itself (`handle(): OrderId`); Arc sends its scalar text.

## Specs

Values cannot be pinned. Read the value from the response, assert its format, and assert that the events went to it:

```typescript
import { Guid } from '@cratis/fundamentals';
import { ChronicleCommandScenario } from '@cratis/arc.chronicle/testing';
import { OrderPlaced, PlaceOrder } from '../PlaceOrder.js';

describe('when placing an order', () => {
    const scenario = ChronicleCommandScenario.for(PlaceOrder, OrderPlaced);
    let result: Awaited<ReturnType<typeof scenario.execute>>;

    beforeAll(async () => { result = await scenario.execute({ customer: 'Contoso' }); });
    afterAll(async () => { await scenario.dispose(); });

    it('should succeed', () => { result.shouldBeSuccessful(); });
    it('should return a UUID', () => { Guid.isGuid(String(result.response)).should.be.true; });
    it('should append to the returned identity', () => {
        result.shouldHaveAppendedEvent(OrderPlaced, String(result.response));
    });
});
```

Pass every event type the command returns to `for(...)`; an unregistered event fails the append.

## Codes, tokens and digests

Off the default path, put the strategy in the concept's `create()` the same way:

```typescript
import { createHash, randomBytes, randomInt } from 'node:crypto';
import { ConceptAs } from '@cratis/fundamentals';

const readable = 'ABCDEFGHJKMNPQRSTUVWXYZ23456789';

export class InviteCode extends ConceptAs<string> {
    static readonly valueType = String;
    static create(): InviteCode {
        return new InviteCode(Array.from({ length: 8 }, () => readable.charAt(randomInt(readable.length))).join(''));
    }
}

export class ApiKey extends ConceptAs<string> {
    static readonly valueType = String;
    static create(): ApiKey { return new ApiKey(randomBytes(32).toString('base64url')); }
    digest(): string { return createHash('sha256').update(this.value, 'utf8').digest('hex'); }
}
```

| Need | Use |
| --- | --- |
| Short code over an alphabet | `randomInt(alphabet.length)` per character: unbiased. Never `% alphabet.length` over random bytes. |
| Secret token or key material | `randomBytes(32)`, then `toString('base64url')` (URL-safe, unpadded) or `toString('hex')` (lowercase) |
| Integer between `min` and `max` inclusive | `randomInt(min, max + 1)`: the upper bound is exclusive, both must be safe integers and the range below 2^48 |
| Fingerprint or stored verifier of a high-entropy token | `createHash('sha256').update(text, 'utf8').digest('hex')`: 64 lowercase hex characters |

## Keep a secret off the causation chain

```typescript
import { field } from '@cratis/fundamentals';
import { command, key } from '@cratis/arc.core';
import { notAudited } from '@cratis/arc.chronicle';

@command()
export class RedeemInvite {
    @field(String) @key() invitation = '';
    @field(InviteCode) @notAudited() code!: InviteCode;

    handle(): InviteRedeemed { return new InviteRedeemed(); }
}
```

- `InviteRedeemed` stands for an event type of your own.
- `@notAudited()` goes on a public instance field only; with standard decorators a static or private field throws when the class is defined. It cannot mark a class or a concept type: mark every field that holds the secret.
- Also withheld without `@notAudited()`: a field marked `@pii()` (from `@cratis/chronicle/compliance`), a value whose concept class is marked `@pii()`, every value of a command class marked `@pii()`, and any field whose name contains `password`, `secret`, `token`, `credential` or `apiKey` in any letter case. Mark secrets anyway; a field named `value` that holds a key is recorded.
- Only strings, numbers, booleans, bigints, `Guid`, dates and times, and concepts over them are recorded, each cut at 1,024 characters; arrays and nested objects are left out.

## Not supported in this SDK

- **Time-ordered UUID, ULID, TypeID**: no generator. Use a random UUID; when a stated need requires one of these, call a vetted generator inside the concept's `create()`.
- **Name-based UUID**: no generator. Derive the value in a vetted version-5 implementation inside the concept, or let the owning .NET service produce it.
- **NanoID, random bytes, integer, SHA-256 digest**: no Cratis API. Use `node:crypto` as in "Codes, tokens and digests". Node has no base32 encoding; prefer `base64url` unless people type the value.
- **Pattern and check algorithms, check validation**: none. Compose the payload with `randomInt` per position, compute the check digits in the concept, and validate received codes with the same function.
- **Generation context**: none, and the command context carries no received time. Read the clock once in `handle()` and reuse that instant for everything the command creates.
- **Generated handler parameters, the automatic freshness guard, captured values on the command context**: none. Generate in `handle()` and return the value; to require an empty source, return the events with an explicit `beforeFirst` scope as in "Generate in the handler and return the value".
- **Spec pins, allowing generation, a fixed clock and tenant for generation**: none. Assert the format and the append target as in "Specs".
