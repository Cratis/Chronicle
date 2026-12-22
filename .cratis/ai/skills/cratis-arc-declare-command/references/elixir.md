<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/elixir.md -->
# Elixir: declare an Arc command

## Contents

- The default: a command module
- Fields
- Callbacks
- What `handle/2` returns
- Context and filters
- Not supported in this SDK

Prerequisite: the `cratis_arc` package with an Arc application module; recording events also needs the Chronicle integration. The membership names are illustrative: the application's own domain language replaces them.

## The default: a command module

Define the runtime once. `mix igniter.install cratis_arc` can install the dependency and analyzer. In the supervision tree start `Gym.Arc` after the configured Chronicle client when recording events. Mount `plug Cratis.Arc.Plug, application: Gym.Arc` before fallback routes in the Plug pipeline.

```elixir
defmodule Gym.Arc do
  use Cratis.Arc.Application, otp_app: :gym
end
```

Arc scans the OTP application's modules. Set `artifacts: [Gym.Memberships.Starting.StartMembership]` on the application only to replace scanning with an explicit list. Keep all intended artifacts in that list. A command is one module:

```elixir
defmodule Gym.Memberships.Starting.StartMembership do
  @moduledoc "Starts a membership."
  use Cratis.Arc.Command

  authorize roles: ["registrar"]
  response :string

  schema do
    field :id, Gym.Memberships.MembershipId, key: true, required: true
    field :plan, :string, required: true
  end

  def handle(%__MODULE__{id: id, plan: plan}, _ctx),
    do: {:append, %Gym.Memberships.MembershipStarted{plan: plan}, id.value}
end
```

- Only `handle/2` is required. The first line of `@moduledoc` becomes the command's summary in the catalog and the generated TypeScript.
- Assuming `MembershipId` wraps a string, the example records an event and returns the ID. Check `/.cratis/commands` or generate proxies with `mix arc.gen.proxies`. POST `/api/memberships/starting/start-membership` executes; POST the same path plus `/validate` to check without preparation or effects. `route_prefix` defaults to `"api"`; `segments_to_skip` defaults to one leading module segment.
- The route follows the module name; `use Cratis.Arc.Command, id: "start-membership"` sets an explicit kebab-case id instead.
- `response :string` declares the type returned to the client for the generated proxy.
- No authorization declaration is open at the artifact level. Use `authorize :authenticated`, `authorize roles: ["registrar"]` (any listed role), or `authorize policy: :can_enroll`; `allow_anonymous()` explicitly allows anonymous access. See `cratis-arc-authorize-request` (where installed).
- For configured availability gates, `available for: ["Staff", "Partners"], not: "Suspended", with: "Enrollment", when: Gym.EnrollmentOpen` requires any named audience, none excluded, the named block, and the condition. `with:` also accepts a list; `when:` accepts condition data or a condition module. Multiple declarations must all hold. Availability is not authorization.

## Fields

| Type | Wire |
| --- | --- |
| `:string`, `:integer`, `:float`, `:boolean`, `:map` | The matching JSON type. |
| `:uuid`, `:date`, `:datetime` | String, `YYYY-MM-DD`, ISO 8601. |
| `{:list, type}` | Array. Lists nest (`{:list, {:list, :integer}}`); the generated client converts the items of the outer list only, so nest JSON-native values. |
| A `Cratis.Chronicle.Concept` module | The primitive it wraps. Use it for identities and other domain values. |
| A module that uses `Cratis.Arc.Schema` | Object. |

| Option | Effect |
| --- | --- |
| `required: true` | Must be present and not nil. |
| `nullable: bool` | May be nil; the default unless `required`. |
| `key: true` | The event source of what the command appends. |
| `default: value`, `doc: "text"` | Struct default; documentation for the generated proxy. |
| `min_length`, `max_length`, `email`, `matches`, `min`, `max`, `greater_than`, `less_than` | Validation rules. |

## Callbacks

Arc checks availability, binds input, authorizes and runs application filters. It combines field rules with `validate/2` results before filtering by `ctx.allowed_severity`; custom validation must not assume field rules passed. Only successful execution proceeds to `provide/2` and then `handle/2`. Call domain modules directly; there is no injected handler parameter.

| Callback | Returns |
| --- | --- |
| `validate/2` | `:ok` or `{:error, result_or_results}` for a cross-field or state-dependent rule. |
| `provide/2` | `:ok`, `{:ok, map}` (merged into `ctx.provided`) or `{:error, results}`. Loads data once after authorization and validation. |
| `handle/2` | The decision. |

```elixir
def validate(%__MODULE__{plan: "retired"}, _ctx),
  do: {:error, Cratis.Arc.Validation.error("Choose an active plan.", [:plan])}
def validate(_command, _ctx), do: :ok

# In a pause command that needs existing state:
def provide(%__MODULE__{id: id}, _ctx) do
  case Gym.Memberships.find(id) do
    nil -> {:error, Cratis.Arc.Validation.error("The membership does not exist.", [:id])}
    membership -> {:ok, %{membership: membership}}
  end
end

def handle(_command, %{provided: %{membership: membership}}),
  do: {:append, %Gym.Memberships.MembershipPaused{until: membership.next_billing}}
```

## What `handle/2` returns

| Return | Meaning |
| --- | --- |
| `{:append, event}` | Record one event on the command's key. |
| `{:append, [event, ...]}` | Record several, in order. |
| `{:append, events, response}` | Record, and return `response` to the client. |
| `{:append, {other_id, event}}` | Record on another event source. |
| `{:append, [event, Cratis.Arc.Schedule.append(key, due, id, event)]}` | Record now and schedule a later event in one transaction. A refused schedule fails the command with a validation result. Needs a kernel that supports scheduled appends. |
| `{:ok, response}` | Succeed without recording. |
| `{:error, result_or_results}` | Refuse with `Cratis.Arc.Validation.error/3` results. |

Do not append in the handler yourself. A handler that returns an event without a `key: true` field or an explicit source id is refused with a `frameworkFailure` result. Each consecutive run of events for one source is appended together. Separate runs append in order, stopping on failure; earlier runs are not rolled back. A Chronicle constraint or concurrency rejection arrives as a validation result with reason `constraintViolation` or `concurrencyViolation`, never as an exception.

## Context and filters

The second argument is a `Cratis.Arc.Context`: `application`, `principal`, `tenant`, `correlation_id`, `causation_id`, `metadata`, `deadline` (monotonic milliseconds or nil), `provided`, `allowed_severity` (highest non-blocking severity, initially -1), and `chronicle` append options. Use trusted principal facts for access, not arbitrary metadata.

For a shared gate configure `config :gym, Gym.Arc, filters: [Gym.TenantGate]`. Filters run in registration order and see the descriptor, not the payload. Return `:ok`, `{:unauthorized, reason}` for access denial, or `{:error, results}` for validation failure.

```elixir
defmodule Gym.TenantGate do
  @behaviour Cratis.Arc.Filter
  def on_command(%{tenant: nil}, _descriptor), do: {:unauthorized, "Tenant required"}
  def on_command(_ctx, _descriptor), do: :ok
end
```

## Not supported in this SDK

- No explicit-offset field annotation: if the original offset matters, accept a string and validate its format before conversion.
- No generated/freshness parameters, DI resolvers, computed key provider or automatic read-model injection: generate server-owned values or load state in server code, use `provide/2` for shared inputs and an explicit source tuple for a computed target.
- No protected-decision or concurrency-scope declaration. A prepared read is not a concurrency guard; enforce the invariant at the authoritative write boundary.
- No arbitrary tuple/union interpreter, response value handlers, operation batches or execution scopes: use the documented tagged outcomes, call collaborators explicitly and bracket owned resources in server code.
- No per-command severity policy: use the pipeline's severity filtering; never encode access denial as a warning.
- No command-level event stream route/type, stream completion, subject or tags declaration: the source tuple changes only the source ID. Delegate specialized writes to the owning Chronicle service; do not also return their events for append.
- No audit-exclusion/PII marker: minimize sensitive input and redact at the logging boundary.
- No arbitrary command path, endpoint group, hidden/protocol-only flag, descriptor builder or controller action wrapper: use module naming and the application route settings, select exposed artifacts explicitly and protect them with authorization. For private work use an ordinary module; for a native HTTP response use a separate Plug route.
