<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/concepts-and-generated-values.md -->
# Concepts, types and generated values

## Contents

- Concepts
- Time of day
- Mapping one concept to another
- Enum concepts
- Composite types
- Concept validation
- Compliance markers
- Generated values
- Choosing a generation strategy

Names in the examples are illustrative.

## Concepts

A concept is a named value over one primitive: `Uuid`, `String`, `Int`, `Decimal`, `Bool`, `Date`, `DateTime` or `Time`. Declare one for every identity and every value with a business meaning, at the application root, and use it instead of the primitive so that two identities can never be confused.

```play
concept PermitId    : Uuid
concept Fee         : Decimal
concept PlateNumber : String
  description "The registration plate as printed on the vehicle."
```

A concept body accepts `description`, `file`, a `generate` line, a `validate` block, compliance settings and `<marker> reason "<text>"`.

## Time of day

Use `Time` for opening hours, cut-offs and similar values, not `String`: it is validated and ordered. It has no date and no zone. Using it selects ESM v86, which the standalone tool accepts from 7.46; an older one answers `PLAY0008`.

```play
concept OpeningTime : Time
```

- **Literal:** quoted `HH:mm`, `HH:mm:ss` or `HH:mm:ss.f` with one to seven fraction digits, `"00:00"` to `"23:59:59.9999999"`. `24:00`, an offset, `Z` and a leap second are refused; nothing is rounded.
- **Order:** within one day, no wrap at midnight, so `23:00` is greater than `01:00`. An opening period that crosses midnight needs its own rule.
- **Admitted comparisons:** with a literal in `require`, `produces when`, command and property `validate` rules, fixed query filters and query tones. `require` and `produces when` also compare two required scalar `Time` command properties.
- **Refused:** `today`, `now`, `date of`, a `DateTime` operand or a comparison rule on a concept over `Time` (`PLAY0268`); a clock mapping onto a `Time` property (`PLAY1181`); an interval endpoint (`PLAY1211`); an event subject (`PLAY0591`). It also cannot be an event source or stream ID, a caller-sourced query key or part of a projection text template. There is no time arithmetic and no way to combine a `Date` with a `Time`; use `DateTime` for an instant.
- **Name:** a concept, type or enum that the application declares as `Time` keeps the name everywhere, and the primitive is then unavailable (`concept Shift : Time` is `PLAY0008`). A contract import named `Time` stays an unresolved import.

A target must admit ESM v86. Stage and the `cratis` CLI bundle their own compiler, which can predate `Time`, so check with the installed tools before using it in a model you render or run. Until they accept it, keep the value a `String` concept and record that as a target gap.

## Mapping one concept to another

A mapping may assign a value between a concept and its primitive (either direction), or from one concept to a different concept over the same primitive. This lets an identifier cross a context boundary while each side keeps its own concept. The mapping is admitted only when all of these hold:

- both sides are over the same primitive, and neither concept is an enumeration;
- neither side is a composite type, and both are single values or both are collections;
- the source is not optional when the target is required;
- any personal-data or secret classification on the source is repeated identically on the target;
- every validation rule the target concept declares is declared identically on the source, because the mapping copies the value without revalidating it.

Anything else stays a type mismatch. To fix one, declare the same rule on the source concept, or type the source as the target concept; do not merge the concepts. The rule applies to every property mapping: `produces`, reaction productions and invocations, and projections. A model that uses the conversion selects language/semantic `29.0`.

## Enum concepts

```play
concept PermitKind : Enum
  resident   = 1
  visitor    = 2
  contractor = 3
```

Members are lowercase-leading names. Give every member a number or none: numbers are unique 32-bit integers and pin the stored identity, so a member can later be reordered or renamed without changing stored data. Number the members of any enum that is stored in an event. In a validation rule a bare member name is the comparison value: `kind != visitor`.

## Composite types

A `type` groups properties into a reusable value shape. It has at least one property, lives at the application root, and is the way to declare a child row or a nested object of a read model.

```play
type Validity
  from  Date
  until Date
```

## Concept validation

Rules on a concept apply wherever the concept is used: command properties, query arguments and generated values.

```play
concept PlateNumber : String
  validate
    not empty message "A plate is required"
    max 12

concept ZoneCode : String
  validate
    matches "^[A-Z]{2}[0-9]{2}$" message "Zone codes look like AB12"

concept PermitNumber : String
  validate checksum luhn
```

A concept rule has no leading property path. The operators are the command rule operators listed under Validation in [commands.md](commands.md), plus `checksum luhn | mod11 | mod97` on `String` concepts. `max` and `min` bound the length of a `String` concept and the value of an `Int` or `Decimal` concept. Each rule may end with `severity information|warning|error` (default `error`) and then `message "<text>"`. A failing concept rule rejects the command or query whatever its severity; severity only controls presentation.

`matches` finds a substring unless the pattern is anchored with `^` and `$`. An absent optional value passes every rule except `not empty`.

A second `validate` block may hold one `file` line or one fenced code block for a rule only code can state. Enum concepts accept `validate` blocks after their members.

## Compliance markers

Markers follow the primitive on the concept line.

| Marker | Meaning |
| --- | --- |
| `pii` (alias `personal`) | The value is personal data. |
| `secret` | The value is an operational secret such as a token. |

| Setting (body line) | Meaning |
| --- | --- |
| `pii reason "<text>"`, `secret reason "<text>"` | Why the marker applies. Report-only. |
| `pii special <category>` | Special-category personal data: `racialOrEthnicOrigin`, `politicalOpinions`, `religiousOrPhilosophicalBeliefs`, `tradeUnionMembership`, `genetic`, `biometric`, `health`, `sexLifeOrSexualOrientation`. At most one. |
| `pii criminal` | Criminal-offence data. |
| `secret scope subject\|namespace\|global` | Which key protects the secret. At most one. |

```play
concept NationalId : String pii
  pii reason "Identifies a natural person"

concept ApiToken : String secret
  secret scope namespace
```

Rules that follow from the markers:

- Markers apply to primitive concepts only, not to enums.
- An identity concept (one used as an `identifier`, a key or a `subject`) cannot be `pii` or `secret`; identify people with an opaque `Uuid` concept.
- Markers are declared intent. Executable binding refuses a model that depends on them (`PLAY0268`), so confirm protection on the selected target rather than from a passing compile.
- Keep a `secret` value out of read models and query results.

## Generated values

A value the system creates belongs to the concept: add one `generate` line, then mark the command property `generated`. The caller never supplies it, and `returns` hands it back.

```play
concept BookingId : Uuid
  generate uuidv7

concept BookingCode : String
  generate nanoid 10 alphabet "ABCDEFGHJKLMNPQRSTUVWXYZ23456789" prefix "BK-"
```

A `Uuid` concept with no `generate` line generates a random UUID when a property is marked `generated`; state a strategy only to change that.

| Strategy | Primitive | Produces |
| --- | --- | --- |
| `uuid` | Uuid, String | Random UUID (the default for a `Uuid` concept). |
| `uuidv7` | Uuid, String | Time-ordered UUID. Creation time is visible in the value. |
| `ulid` | String | 26 characters, time-ordered, uppercase unless `case lower`. |
| `typeid "<prefix>"` | String | `<prefix>_` followed by a time-ordered identity. Lowercase prefix, up to 63 characters. |
| `nanoid [<size>]` | String | Compact random text. Size 1–256, 21 when omitted. |
| `bytes <count> base64url\|hex\|base32` | String | `<count>` random bytes (1–512) in the chosen encoding. |
| `pattern "<pattern>"` | String | Readable reference. `#` digit, `?` letter A–Z, `*` letter or digit, `{yyyy}` `{yy}` `{MM}` `{dd}` UTC date parts, character classes and repeats. |
| `random <min>..<max>` | Int | A number in the inclusive range. A value, never an identifier. |
| `rule <Name>` | String | Host code produces the value. Requires exactly one `file` or fenced block under the line. |
| `sequence` | — | Reserved. Not admitted (`PLAY0682`); do not imitate a sequence in a handler, because reading the highest value and adding one races. |

| Modifier | Applies to | Effect |
| --- | --- | --- |
| `prefix "<text>"` | uuid, uuidv7 (String-backed), ulid, nanoid, bytes | Literal prefix, at most 32 printable ASCII characters. |
| `case lower\|upper` | String uuid/uuidv7, ulid, hex or base32 bytes | Case of the encoded part, never of the prefix. |
| `alphabet "<chars>"` | nanoid | Replaces the whole alphabet with these distinct characters. |
| `checksum luhn\|mod11\|mod97` | pattern | Appends check digits (two for `mod97`). Declare `validate checksum <same>` on the concept so supplied values are checked too. |

```play
concept InvoiceRef : String
  generate pattern "INV-{yyyy}-######" checksum luhn
  validate checksum luhn

concept QueueTicket : Int
  generate random 1000..9999

concept SessionToken : String
  generate bytes 32 base64url

concept OrderRef : String
  generate typeid "order"
```

Rules:

- One `generate` line per concept.
- `generated` is accepted only on a required scalar command property.
- A generated value is independent each time: `pattern` and `random` promise neither order nor uniqueness. When uniqueness matters, add a `constraint` on the produced event.
- Never compute the highest value plus one in a handler: concurrent commands read the same value and produce duplicates, and a failure after taking a number leaves a gap. A unique constraint rejects a duplicate append; it does not draw a new value, so the caller resubmits. A `pattern` date or checksum adds readability and typo detection, not randomness, and no order within the same date segment. Keep a readable reference as its own property, separate from the generated identity of the event source.
- The concept's `validate` rules must accept what the strategy produces. The compiler tries to prove each rule against every value the strategy can produce: a proven rule is silent, a refuted one is an error that quotes a violating value, and one it cannot decide is a warning with the reason.

| Code | Meaning | Change |
| --- | --- | --- |
| `PLAY0688` (error) | The strategy can produce a value this rule rejects. | Change the strategy or the rule. When a repair is offered, it rewrites the rule to match the strategy's shape; review it, because the rule also validates supplied and stored values. No repair is offered when the strategy has no bounded, deterministic shape. |
| `PLAY0689` (warning) | Consistency could not be proven, for example for an opaque rule. Passing samples are not proof. | Prefer a declarative rule, or accept the warning knowingly. |
| `PLAY0684` (error) | A generated identifier has fewer than 64 random bits. | Lengthen it or widen the alphabet. |
| `PLAY0683` (warning) | A generated non-identifier property has fewer than 64 random bits. | Lengthen it, or add a unique `constraint` on the event property it maps to. |
| `PLAY0691` (error) | The pattern is too complex to assess. | Simplify the pattern. |
| `PLAY0692` (error) | No value satisfies both the pattern and its checksum. | Change the digit positions or the pattern. |

Through MCP, `declaration-details` for the concept reports under `generation`:

- `entropyBits`: the random bits, or null with `entropyUnknownReason` when they cannot be assessed (an opaque `rule` strategy, an invalid or too complex pattern).
- `derivedPattern`: the shape a repair would write, or null with `derivedPatternUnknownReason`. When it is null, `PLAY0688` has no repair; change the strategy or the rule by hand.
- `rules[].status`: `proven`, `refuted` with a `witness`, or `unproven` with a `reason`.

In a specification, pin a generated identifier with `for` and any other generated property with `generated <name> = <value>`; the evaluator never draws randomness. See the `cratis-screenplay-specify-outcome` skill.

## Choosing a generation strategy

| Need | Choose |
| --- | --- |
| Ordinary identity | A `Uuid` concept with no `generate` line |
| Identities that sort by creation time | `uuidv7` |
| Compact, sortable text identity | `ulid` |
| Text identity that shows its kind | `typeid` |
| Short opaque code for a person to type | `nanoid` with a reduced `alphabet` |
| Token with a stated number of random bits | `bytes` |
| Readable reference with a date and check digit | `pattern` with `checksum` |
| Consecutive or gap-free number | Not available in Screenplay: `generate sequence` is refused (`PLAY0682`). Use `pattern` with a UTC date segment and random digits plus a single-property `unique <property> on <Event>` constraint, and tell stakeholders the values are neither consecutive, ordered within a date, nor gap-free |
| Numeric ticket | `random` |
| Anything else, including tenant-bearing values | `rule` |

Do not generate a value the caller already knows or that another system assigns; take it as an ordinary property.
