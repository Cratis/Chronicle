---
name: cratis-fundamentals-name-value
description: Use when choosing how a new identity, code, token or reference number is produced (random or time-ordered UUID, ULID, TypeID, NanoID, random bytes, a pattern with check digits, a digest), making a concept generate its own value, letting a command generate a value on the server and pinning it in specs, or deciding where a concept shared by several slices lives. Not for declaring a concept or fixing how it serializes, binds or persists (use cratis-fundamentals-concept).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/SKILL.md -->

# Naming and generating values

## Contents

- Who chooses the value
- How generation behaves
- Default path
- Choose a strategy
- Capability catalog
- Where a shared value lives
- Done when

A concept names a value; this skill decides **who chooses a new value, how it is produced and where a shared one lives**. Declaring the concept and how it travels belong to `cratis-fundamentals-concept`. Names such as `OrderId`, `InviteCode` and `ApiKey` are illustrative.

## Who chooses the value

| The value is | Do this |
| --- | --- |
| A reference to existing state (the order to cancel) | A command input. Never generate a replacement: the caller's choice is the point. |
| New and owned by the application (the identity of what is being created, a code, a token) | Generate it on the server through the concept's own factory. |
| Derived from an input, the same every time | A name-based UUID or a digest, never a random value, and only from stable, non-sensitive input: anyone who knows the namespace and the input can recompute it. When the input is personal data or a secret and the value is an event-source identity, allocate an opaque identity once, store it, reuse it for that entity, and keep the input in protected event content (a property marked as personal data). An event-source identity is stored in plain text and is never protected by Chronicle's personal-data handling, even where an SDK accepts a personal-data marker on its type. |
| The identity of something a retried request creates | The identity chosen on the first attempt, never a fresh value per attempt. Reach it by one of: the caller sends the same identity on every retry; it is derived only from stable, non-sensitive input; or the server allocates an opaque identity once under a caller-supplied operation key and every attempt uses the stored one. For the last, claim the key atomically (for example a conditional insert that, on conflict, rereads the stored identity) and append only with the identity that won; an unchecked read followed by an unconditional write lets overlapping attempts store different identities and both append, because the empty-source check covers only the source being appended to. Append the create requiring the whole event source to be empty, because the automatic guard covers only server-generated values. A retry after an attempt that committed is then rejected with a concurrency violation and appends nothing; a retry after an attempt that did not commit appends. A keyed append (C# only) reports a retry as already appended only when the key and the whole event match (type, generation, content, event source, stream and subject), and as already appended after erasure when that event was since erased; a different event under the same key is refused as a key conflict. Keyed appends are refused inside a unit of work, so they cannot carry the events a command returns or stages: append immediately, supply the empty-source scope on that append yourself, and never put personal data in the key. Add a unique constraint on a natural key only when that key must stay unique across identities. |
| A gap-free number (invoice numbers) | A coordinated counter. No generator produces consecutive values. |

Whether an identity is an event-source identity or a plain one is a declaration choice (`cratis-fundamentals-concept`); generation is the same for both.

## How generation behaves

- **Randomness.** The Fundamentals generators use cryptographically secure randomness. Where an SDK has no generator, use the platform's cryptographic random source, never a general-purpose pseudo-random function, because identities and codes must not be predictable.
- **The concept owns the strategy.** A self-generating concept declares a static factory, either plain or taking a generation context. Call sites ask the concept for a new value instead of repeating the strategy, so the format lives in one place.
- **Generation context.** The current instant and the tenant (the default tenant is the zero UUID as text). Context forms take their time from the operation, so every value made during one operation carries the same instant and specs can fix it; context-free forms read the clock at the call. A context without a time is rejected, and time-ordered values reject times before the Unix epoch. A pattern with a date segment requires a context and never reads today's date by itself.
- **Time-ordered values** reveal their creation time and are not monotonic within one millisecond.
- **Server-generated command values (C# only).** A handler parameter marked as generated is not part of the request or the generated client proxy. The host creates it only after authorization, input validation and the command's provide step have let the command continue, so the value is never evidence for them. It uses the context form when the concept has both factories, with the command's received time and tenant. The value must pass the concept's validator; any failing rule, at any severity, is a server fault returned as an exception result, not a validation failure. Accepted values are captured on the command context in resolution order. With the Chronicle integration a generated append target is guarded by default: events appended to it require the whole event source to be empty, a collision is a concurrency violation, and the handler is not rerun. Other SDKs never guard automatically; where a command can return events with a concurrency scope, require an empty source explicitly whenever a generated value with few random bits becomes the event source. Your language reference shows the scope or the alternative.
- **Specs (C# only).** Command scenarios are strict: an unpinned generated parameter fails the command unless the scenario allows generation. A pin is the concept value (not its primitive), matched by case-sensitive name, and still passes validation. To test the factory itself, allow generation and fix the scenario's clock and tenant.
- **Limits of generation.** It does not make a command idempotent (a retry can choose a different value), does not prove a value is absent from storage, and is not evidence for authorization; a short code proves nothing without an expiry and a check. A generator is not an allocator: it never yields consecutive or gap-free numbers. A pattern is a format, not a secret, and a check digit catches typing mistakes, not forgery.

## Default path

1. Make the identity concept self-generating with a random UUID. Choose another strategy only for a stated need in "Choose a strategy".
2. Ask for the new value as a server-generated handler parameter and return it as the command response. (C# only; where the SDK has none, call the concept's factory inside the handler and return the value.) When a retry must reach the same identity, do not generate a fresh value per attempt: reach it as "Who chooses the value" describes for retried creates, and take a caller-supplied identity as a command input.
3. For a generated value, pin it by name in specs and assert that the response and the appended event use it. (C# only; where pins do not exist, read the value from the response and assert its format.) For an identity a retry reuses, send the same request twice without a pin that forces the same identity (allow generation instead where the handler has a generated parameter), and assert that the first appended the expected create on the expected event source and that the second appended nothing.
4. Check: the request contract has no field for a server-generated value, a caller-supplied identity is a command input the server never replaces, and the spec asserts the exact value or the format.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

## Choose a strategy

| Need | Strategy | Trade-off |
| --- | --- | --- |
| Ordinary entity identity | Random UUID | Default; reveals nothing, does not sort |
| UUID column that should append to indexes | Time-ordered UUID (v7) | Reveals creation time |
| Sortable string identity | ULID | 80 random bits; reveals creation time |
| Identity that names its kind in logs and URLs | TypeID with a prefix | Time-ordered; prefix rules apply |
| Same input must give the same identity | Name-based UUID (v5) | Guessable by anyone who knows namespace and name; only from stable, non-sensitive input. For an event-source identity whose input is personal data or a secret, allocate an opaque identity once and keep the input in protected event content |
| Compact URL-safe string | NanoID with defaults | 21 characters, 126 random bits |
| Code people read or type | Pattern, or NanoID with a look-alike-free alphabet | Few random bits: back it with a uniqueness check; never an identity |
| Numeric ticket | Integer in an inclusive range | Not a sequence, low entropy |
| Token, API key, reset link | 32 random bytes | Secret: store only a digest for presented tokens; keep it out of logs and event payloads |
| Recoverable secret (TOTP seed, key material) | Random bytes, base32 for typing | Keep in protected storage, never in an event |
| Fingerprint or stored verifier of a high-entropy token | SHA-256 digest | Not for passwords, PINs or short codes; a digest of personal data is still personal data |

Shortening a value lowers its random bits; the chance of any collision reaches 1% at about √(2 × 2^bits × ln(1/0.99)) values.

## Capability catalog

Not every SDK ships every item below. Your language reference names the exact API, states what the SDK lacks and gives the platform equivalent to use instead.

**Generators**:

- **Random UUID**: RFC 9562 version 4. The default identity.
- **Time-ordered UUID**, with or without a context: version 7. Index-friendly UUID keys.
- **Name-based UUID** from a namespace UUID and a name (C# only): version 5, deterministic; canonicalize the name first.
- **ULID**, with or without a context: 26 uppercase Crockford base32 characters. Sortable string identity.
- **TypeID** from a prefix, with or without a context: prefix (empty, or up to 63 lowercase letters and underscores starting and ending with a letter), `_`, then 26 lowercase characters encoding a UUID v7. Self-describing identity.
- **NanoID**: size 1–256 (default 21) over an alphabet of 2–256 distinct printable ASCII characters (default URL-safe 64). Short codes.
- **Random bytes**: 1–512 bytes as URL-safe base64 without padding (default), lowercase hex, or uppercase base32 without padding. Secrets.
- **Integer** between an inclusive minimum and maximum (64-bit). Numeric tickets.
- **Pattern**, with or without a context, optionally with a check algorithm. Readable reference numbers.
- **Check validation** of a value against an algorithm. Validate received or stored codes; it requires exact trailing check digits.
- **SHA-256 digest** of text (C# only): 64 lowercase hex characters of the UTF-8 bytes. Fingerprints and token verifiers.

**Pattern language**: `#` digit; `?` uppercase letter; `*` digit or uppercase letter; `[A-F0-9]` a character class; `{n}` or `{m,n}` repeats the preceding token (1 ≤ m ≤ n ≤ 64); `{yyyy}`, `{yy}`, `{MM}`, `{dd}` a UTC date segment from the context; any other printable ASCII is literal. Outside a class escape `# ? * [ ] { } \` with a backslash; inside a class escape `]`, `-` and `\`. A pattern needs at least one random token (`#`, `?`, `*` or a class), but a one-character class such as `[A]` satisfies that rule while adding no randomness: count only tokens with several choices when judging how many values a pattern can produce. The result is at most 256 characters including check digits, and every distinct string is equally likely. Building the generator is bounded too: at most 2,048 unrolled character positions, 10,000 distinct automaton states and 100,000,000 operations, so long variable repeats or classes combined with a check algorithm can be rejected even under 256 characters. An invalid pattern or one over a limit is rejected, never silently changed.

**Check algorithms**: none (default); Luhn (one digit); Mod11 (one digit; payloads whose check would be 10 are excluded before sampling); Mod97 (two digits, ISO 7064 MOD 97-10). Every ASCII digit in the payload counts, including digits in literals and dates. A check digit catches typing mistakes; it is neither authentication nor uniqueness.

**Generation context**: an instant and a tenant, plus a default-tenant constant.

**Self-generating concept**: a plain static factory, or one taking the generation context. Your language reference names the contract or convention; only C# enforces the factory at compile time and calls it for you.

**Server-generated command values** (C# only; other SDKs generate inside the handler):

- Mark a handler parameter as generated; the name defaults to the parameter name. Give an explicit name only when specs must survive a parameter rename.
- Freshness: guarded (default) or unguarded. Choose unguarded only when the generated value targets a destination that may already have events.
- Captures on the command context: ordered entries of order, name, type, value and freshness, plus a typed lookup by name.
- Failures: an invalid declaration or no factory for the type (the handler cannot be built); a value rejected by its concept rules; a missing received time; a guarded target that already has events; another concurrency scope supplied for a guarded target.
- Compile-time analyzers report invalid declarations, a provide step supplying a generated type, a concept with both factories, an aggregate for the command's own key next to a generated append target, and inline factory calls that could become generated parameters.

**Spec controls** (C# only): pin a value by name; pin a value for a nested command type; allow generation; fix the clock; fix the tenant; read the captured values. Configure all of them before the first execution. Spec failures: an unpinned value in a strict scenario; a pin of the wrong type; configuring after the first execution.

**Keep a secret off the causation chain**: where the SDK records command values in the causation of appended events, a not-audited marker withholds a value; where it records none automatically, never add a secret to causation yourself. Your language reference states which applies and where the marker goes. The marker does not encrypt and does not cover event payloads, responses or logs; personal data marked for compliance is already withheld. Encrypting stored values belongs to `cratis-chronicle-protect-personal-data`.

## Where a shared value lives

- Keep a concept with the slice that owns its meaning. When a second slice uses the **same meaning**, not merely the same shape, move it one level up: to the feature when slices of one feature share it, to the module when features share it. Never a technical `Concepts` folder.
- Promote a value when its meaning, rules, protection or format must travel with it, and reuse an existing shared concept that already owns that meaning.
- Two slices that both hold "a name" usually own two concepts.
- Use the factories, conversions and sentinels a concept actually provides; do not add a factory or a "not set" value to every concept by habit.
- Changing a generation strategy changes only new values; old values stay valid only if every reader still accepts their format. Changing the wrapped type is a schema change (`cratis-fundamentals-concept`).

## Done when

- Every new identity, code or token the server chooses is produced by its concept's factory with a strategy chosen from the table above; caller-selected references and caller-supplied identities are inputs the server never replaces, and a retried create reuses its first attempt's identity.
- No value that must be unguessable comes from a non-cryptographic source.
- Specs fix each generated value (or the clock and tenant) and assert the exact value or its format; a create a retry may repeat is tested, without a pin that forces the reused identity, to append once on the expected source and nothing the second time.
- Each shared concept sits at the lowest level that contains every slice using its meaning.
