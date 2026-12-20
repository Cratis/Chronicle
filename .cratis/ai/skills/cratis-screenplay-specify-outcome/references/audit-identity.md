<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/audit-identity.md -->
# Audit identity in specifications

Read this when a command or `when append` writes an audit value such as `registeredBy = $context.identity.name`, or when `given identity` fails to compile.

## Caller and identity are two fixtures

- `given caller` (or `given caller as <Persona>`) **authorizes**: it supplies authentication, roles and claims for gates. It never supplies audit values.
- `given identity` supplies the **audit values** (`subject`, `name`, `userName`) for the `when` step. It never authenticates and never changes an authorization outcome; an unauthenticated scenario can declare it.
- Do not fill one to satisfy the other. A persona, caller claims, the process and the environment never supply the identity, and `given identity` never satisfies a gate. A command with an effective gate needs `given caller` and, when it records audit values, `given identity`.
- It is independent of `given clock`. A clock supplies time only, so audit reads stay `Unsupported` with a clock alone.

## Rules

- Zero or one block per specification, written as a bare `given identity` header, a sibling of `given caller`.
- Children `subject "<text>"`, `name "<text>"` and `userName "<text>"`: at least one, each at most once, any order, quoted string literals only. No expressions, case references or inline value on the header.
- An omitted child is the empty string. Declare `name ""` to state an explicitly empty audit identity.
- The values reach the portable audit paths: `$context.identity.id|name|userName` (or `$identity.*` with the same members) and `$context.causedBy.subject|name|userName`. `id` and `subject` are the same value.
- The fixture is the identity of the `when` command or `when append`, and appended events carry it as `causedBy`. `given` history events carry none, and a reaction-invoked command does not inherit it as a caller.
- Without the fixture, a mapping that reads these paths is `Unsupported`, never a pass. Leave it unverified or add the fixture; never rewrite the model to avoid the read.
- An audit field such as `registeredBy` is provable only with the fixture, so write it whenever a scenario asserts one.

## Example

```play excerpt
specification RegisteringRecordsTheClerk
  given caller as BillingClerk
  given identity
    subject "clerk-1"
    name "Ada Clerk"
    userName "ada"
  given clock "2026-01-05T09:00:00Z"
  when RegisterAccount
    accountNumber = "A-100"
  then AccountRegistered
    accountNumber = "A-100"
    registeredBy = "Ada Clerk"
```

The command maps `registeredBy = $context.identity.name`. The caller proves the clerk may register; the identity proves who is recorded.

## Diagnostics

| Code | Meaning | Repair |
| --- | --- | --- |
| `PLAY1247` | The `given identity` block has no field. | Add at least one `subject`, `name` or `userName` string literal. |
| `PLAY1248` | More than one `given identity` block in a specification. | Keep one block. |
| `PLAY1249` | A field is repeated. | State each of `subject`, `name` and `userName` at most once. |
| `PLAY1250` | The header has an inline value, or a field is not a string literal. | Use a bare `given identity` header and quoted literals on the indented field lines. |
| `PLAY1251` | An unknown child. | Use only `subject`, `name` and `userName`. |

All five are errors.
