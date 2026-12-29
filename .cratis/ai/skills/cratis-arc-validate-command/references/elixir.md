<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/elixir.md -->
# Validate a command in Elixir

In a Mix application using `:cratis_arc`, edit the existing module that uses `Cratis.Arc.Command`. Add rules to its `schema` and leave its authorization and handler in place. No validator registration is needed. Names below are illustrative.

## Field rules

```elixir
schema do
  field :dock_code, :string, required: true, min_length: 2, max_length: 8,
    matches: "^[A-Z][0-9]+$"
  field :contact, :string, email: true
  field :pallets, :integer, min: 1, max: 20
  field :load_ratio, :float, greater_than: 0, less_than: 1
end
```

- `required: true` rejects `nil` and `""`, including when wrapped in `%{value: value}`. It does not trim whitespace or reject an empty list. Without it, `nil` skips the other field rules.
- `min_length` and `max_length` are inclusive `String.length/1` bounds; combine them for a range, or set both to the same length for an exact size.
- `email` checks basic address syntax. `matches` takes a **pattern string**, not a Regex struct; anchor it for a whole-field match. Use syntax valid both in Elixir and JavaScript if generating proxies.
- `min` and `max` include their endpoints; `greater_than` and `less_than` exclude them. Combine the desired bounds on a number field. String and numeric checks apply to bound binaries and numbers respectively; they do not coerce inputs.

The generated TypeScript command validator emits field rules for `:string`, only numeric comparisons for `:integer` and `:float`, and none for other types. Custom callbacks stay on the server.

## Command and context rules

Define `validate/2` in the same command. It receives the bound struct and a `Cratis.Arc.Context` after authorization and command filters. Arc collects declarative findings **and still calls the callback**, so handle missing values before doing arithmetic or a lookup.

```elixir
alias Cratis.Arc.Validation

def validate(%{dock_code: "N1", pallets: n}, _ctx) when is_integer(n) and n > 8 do
  {:error, Validation.warning("Split the load at this dock.", [:pallets],
    state: %{limit: 8}, reason_detail: "dockLoad")}
end

def validate(_command, _ctx), do: :ok
```

Return `:ok` or `{:error, finding_or_list}`. Use `Validation.error("Choose another dock.", [:dock_code])` for a blocking rule. Atom members become camelCase (`dockCode`); strings are passed through, so use wire names for explicit nested paths. Omit members for command-wide feedback. Errors default to severity `:error` and reason `"rule"`; `severity: :information` makes an informational finding. `state:` and `reason_detail:` are optional, omitted on the wire when nil. Only send client-safe values.

For a decision read, call the application's context module directly, e.g. `Docks.fetch(ctx.tenant, command.dock_code)`; verify existence and ownership, using `ctx.principal` where needed. The command's `provide/2` runs **after** validation: don't expect its values here. Keep validation side-effect free. A read does not protect the subsequent append against changes; use `cratis-chronicle-protect-decision` for that guarantee.

Branch on `reason`, not messages. Distinguish `rule` from `malformedRequest` (binding), `constraintViolation` (append constraint), `concurrencyViolation` (stale decision) and `frameworkFailure`. For a failed lookup service, report a dependency failure, e.g. `Validation.error("Dock data unavailable.", [], reason: "dependencyUnavailable")`, not a rejection of the dock. Handle unknown reasons. A raised validator exception takes the exception path; don't assume it becomes a finding with `validatorFailed`.

## Allowance and preflight

Wire severities are unknown (0), information (1), warning (2), error (3). By default `allowed_severity` is -1: every finding blocks. With `X-Allowed-Severity: 2`, input findings at or below warning disappear; only remaining findings prevent handling. HTTP accepts integers 0–3, clamps 3 to 2, and ignores malformed or out-of-range headers. This is not an authorization bypass. In trusted code, `Cratis.Arc.execute(Shipping.Arc, command, allowed_severity: 1)` tolerates up to information; do not forward an unchecked request value. A `{:error, findings}` return from `provide/2` or `handle/2` ends execution without appending. If the allowance removes every finding, HTTP still reports `200` and `isSuccess: true`; a refusal from `provide/2` does not call the handler. Use `Validation.error` for a refusal that must block HTTP callers.

Use `POST <command route>/validate` or `Cratis.Arc.execute(Shipping.Arc, command, validate_only: true)` for early feedback. Arc checks availability, binding, authorization, filters and validation but skips `provide/2` and `handle/2`. In an Arc LiveView with a command form assigned by `assign_form`, use `validate_form(socket, :form, params)`. Execute still validates independently. Test an authorized request with an empty `dockCode`: expect HTTP 400, `isValid: false`, a finding naming `dockCode`, and no write. Submit a valid request and check the intended write.

## Not supported in this SDK

- Separate declarative not-null, null, empty, equality/inequality, phone, URL, credit-card and digit-limit checks: implement the precise predicate in `validate/2`. There is no single interval option; pair bounds as above.
- Model/concept validator registration, explicit concept validators, child/each rule DSL, concept or traversal exclusions and command-wide opt-out: call shared functions on the relevant values in `validate/2` and explicitly attribute findings to the wire members. Leave off field rules you intend to replace.
- Registered/scoped validator factories, injected decision models, async predicate and conditional/operation-specific rule DSLs: use ordinary function calls, pattern matching and guards in the command callback. Keep dependency failures distinct from business refusals.
- Configurable HTTP allowance cap, ignore switch or per-command blocking floor: use errors for mandatory HTTP refusals; strip the header at a trusted boundary if callers must not relax validation at all.
