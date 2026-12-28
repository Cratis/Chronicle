<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/policies-and-purposes.md -->
# Policies, personas and processing purposes

## Contents

- Policies
- Attaching a policy
- Policies that decide from state
- Public commands and queries
- Personas
- Roles
- Processing purposes

## Policies

Names in the examples are illustrative.

A `policy` names an access rule once, at the application root.

```play
policy Dispatchers
  require authenticated and (role "Dispatcher" or role "FleetManager")
```

One `require` line, built from:

| Term | True when |
| --- | --- |
| `authenticated` | The caller is signed in. |
| `anonymous` | Every caller passes, signed in or not. It must be the whole condition; see [Public commands and queries](#public-commands-and-queries). |
| `role "<role>"` | The caller has the role. |
| `group "<group>"` | The caller has a `groups` claim with that exact name (claim type compared ignoring case, value case-sensitive). |
| `claim "<claim>" matches subject` | The claim equals the identifier the command or query acts on. |
| `claim "<claim>" matches "<value>"` or `matches <property path>` | The claim equals a constant or a property of the authorized command or query. |
| `not`, `and`, `or`, parentheses | Combination; `and` binds tighter than `or`. |

Declare a group at the application root when a policy checks membership by name (ESM v80; a model with neither a group nor a `group` condition keeps its earlier version):

```play excerpt
group FinanceTeam
  description "The people in the finance department who handle invoices"

policy IsFinanceDepartment
  require group "FinanceTeam" or claim "department" matches "Finance"
```

- `group <Name>` has one optional `description "<text>"` line. Names are case-sensitive and unique across files (`PLAY1235`); a malformed header or body is `PLAY1234`; a `group` atom without a quoted name is `PLAY1233`.
- A local name a policy uses must be declared (`PLAY1236`), even if no group is declared. Write `prefix:name` for a group another system owns.
- A group says who belongs together; a role says what someone can do. Groups carry no roles and do not nest in the model: Cratis Identity assigns roles to groups at runtime, per tenant. Screens and availability reach groups only through a policy.
- A reaction that `runs as system` has no group claims.
- A policy never names a tenant or a person. Who belongs to a group or holds a role is runtime data, so the model stays the same for every tenant.

A policy may instead hold one `file <path>` or one fenced code block, never both a body and `require` (`PLAY0440`). A declarative policy is evaluated by specifications; a code body is opaque. Signing in identifies the caller; it does not satisfy a role or claim.

## Attaching a policy

`authorize <policy expression>` goes on a module, a feature, a command, a query or a toolbar button. Every enclosing gate must also pass, so an inner policy can narrow access and never widen it. Repeated lines combine with `and`. Authorization runs before validation; a refused call produces nothing.

Prove a gate change with specifications in the gated slice: one with a caller the gate allows (`given caller` with `authenticated` and the roles or claims, or `given caller as <Persona>`) reaching the success outcome, and one with a caller the gate refuses ending in `then denied` (the typed `Unauthorized` rejection, never `then error`; for a query, after `when query` or a `then query` with arguments and no `result`). An `anonymous`-only gate refuses no one, so it needs only the allowed case. An opaque (`file` or fenced) policy without an executing provider returns unsupported, which `then denied` never matches; prove such a gate in the execution target instead. Write them with `cratis-screenplay-specify-outcome`.

`authorize` decides who may call. Whether a capability is offered at all (plan, rollout, suspension) is `available`, taught in the `cratis-screenplay-availability` (profile `cratis/screenplay`) skill.

## Policies that decide from state

```play
policy PlanAllowsExport
  reads SitePlan as plan by siteId
  require authenticated and plan.exportEnabled == true
```

- `reads <ReadModel> [as <alias>] [by <property>]`: `by` names a property of the command or query being authorized.
- A read that finds nothing denies.
- Executable binding admits a read property compared with a constant of its scalar type, or with the caller's identifier or user name: `require authenticated and article.author == $identity.id`, or `item.holder == $identity.userName` (ESM v87, so the target must admit v87). Both comparisons need a required text property and `==` or `!=`, and are case-sensitive. Compare with the detail the event recorded: when it stores the user name, use `$identity.userName`. A caller without the value the policy reads is denied by the whole policy, in specifications and in the application Stage renders: also with `!=`, under `not`, and when another `or` branch would allow it. The identifier never stands in for a missing user name, or the other way around. Give the caller fixture that value (`id "<id>"` or `userName "<name>"` under `given caller`) in every specification that expects access, and add one without it that expects denial. When a role alone should be enough, authorize with a separate policy for it: `authorize <OwnerPolicy> or <RolePolicy>`. Comparing with any other caller detail or with a property of the authorized call compiles and is refused at binding (`PLAY0268`).
- A policy may declare typed inputs as `<input> <Type>` property lines so it does not depend on how each command names its key; the command or query then maps them as `<input> = <property>` lines beneath `authorize <Policy>`, and an unmapped input takes the same-named property.

## Public commands and queries

Leaving `authorize` off states no access requirement. To declare that something is public (browsing a catalog, signing up), name a policy that requires `anonymous` and authorize with it:

```play
policy Anyone
  require anonymous
```

`anonymous` admits everyone, so it is the whole authorization of what it gates. Put it on the individual public commands and queries, and keep other gates off their module and feature.

| Code | Refused because |
| --- | --- |
| `PLAY0804` | `anonymous` is combined with another condition in `require`. |
| `PLAY0805` | `not anonymous`. Write `require authenticated`. |
| `PLAY0806` | An `authorize` line names an anonymous policy together with another policy. |
| `PLAY0807` | A command or query (graph queries included) has an anonymous gate and another gate on itself, its feature or its module. |

A host-wide sign-in requirement can still stop a caller before a public operation is reached; check the host's authentication settings too.

## Personas

A `persona` names a kind of person the application serves, at the application root.

```play excerpt
persona Dispatcher
  goal "Keep every vehicle assigned and moving."
  policy Dispatchers
```

`goal` lines record intent; `policy` ties the persona to its access rule; `position` and `size` only preserve a board arrangement. Specifications use `given caller as <Persona>` to run as one.

## Roles

A policy requires a role by name (`require role "Maintainer"`). A top-level `role <Name>` declares the roles the application owns, beside `policy` and `persona`, in any file of the model folder:

```play excerpt
role Maintainer
  description "Runs the organization's workspace"
  carries Member
  carries cratis-identity:access-administrator

role Operator
  description "Keeps the service running for every organization"
  carries Maintainer
  operator only
```

- The name starts with a letter or underscore, then letters, digits, `_`, `.`, `:` or `-`. Names compare case-sensitively; declare each once.
- `description "<text>"` is shown to whoever assigns the role.
- `carries <Role>` (one line each) gives the holder the carried role too. A role cannot carry itself, directly or through others.
- `operator only` means only the operator of the application may assign it, never a tenant access administrator. Written once, with nothing indented under it.
- Only an `operator only` role may carry another `operator only` role, directly or through other roles (`PLAY1258`, error). Remove the carry, or mark the carrying role `operator only` if only the operator should assign it.
- A role written `prefix:name` belongs to another system. Cratis Identity owns `cratis-identity:access-administrator` (assign roles to people, groups and machine callers in a tenant) and `cratis-identity:access-reader` (see who holds which role). Do not declare them; carry them or require them in a policy.
- Once the application declares any role, a `require role` or `carries` naming an undeclared role without a `prefix:` is warned (`PLAY1227`); personas are checked through their policies. An application with no `role` is not checked.
- Errors: `PLAY1224` malformed declaration, `PLAY1225` declared twice, `PLAY1226` carries itself.
- Declarations are contract metadata (ESM v78 `application.roles`); a model without roles keeps its earlier version. They change no policy decision: the evaluator does not expand `carries`, so whoever assigns roles must give the carried ones.

## Processing purposes

A `purpose` records why the application uses personal data. It is reporting metadata: it enforces nothing and does not establish lawfulness.

```play
purpose FleetOperations
  description "Running the fleet day to day."
  basis contract
  subjects driver
  retention "5 years after the vehicle is retired"
  recipient "Insurance provider"

module Fleet
  purpose FleetOperations
```

| Line | Value |
| --- | --- |
| `basis` | `consent`, `contract`, `legalObligation`, `vitalInterests`, `publicTask`, `legitimateInterests`; optional quoted legal reference. |
| `interest` | Quoted legitimate-interest statement. |
| `condition` | For special-category data: `explicitConsent`, `employmentLaw`, `vitalInterests`, `notForProfit`, `madePublic`, `legalClaims`, `substantialPublicInterest`, `healthCare`, `publicHealth`, `research`. |
| `authorization` | Quoted authorization in law for criminal-offence data. |
| `subjects` | Comma-separated categories of data subjects. |
| `retention` | Quoted period or criteria. |
| `recipient` | Quoted recipient category. Repeatable. |
| `transfer "<destination>" safeguard "<safeguard>"` | Repeatable. |
| `erasure exception` | `expression`, `legalObligation`, `publicTask`, `publicHealth`, `archiving`, `legalClaims`. |

Reference a purpose with a `purpose <Name>` line on the module, feature or slice that uses the data. Mark the personal values themselves with `pii` on their concepts (see Compliance markers in [concepts-and-generated-values.md](concepts-and-generated-values.md)). `screenplay report processing` produces the record of processing from these declarations, and the `purposes` completeness check reports slices that handle personal data without a purpose.
