<!-- cratis-ai-managed: skills/cratis-arc-invoke-command/references/elixir.md -->
# Invoke a command in Elixir

Use the owning application's `:cratis_arc` Mix dependency and running Arc supervisor. Names below are illustrative. For example, `Dispatch.Arc` uses `Cratis.Arc.Application, otp_app: :dispatch`; start it after the configured Chronicle client. Arc discovers commands in that OTP application unless configured with an explicit `artifacts:` list.

## Execute and interpret the result

```elixir
alias Cratis.Arc
alias Cratis.Arc.CommandResult
alias Dispatch.Parcels.ReleaseParcel

opts = [principal: principal, tenant: tenant, correlation_id: job_id,
        causation_id: trigger_id, metadata: %{"origin" => "dispatch-job"}]
command = %ReleaseParcel{parcel_id: parcel_id}
result = Arc.execute(Dispatch.Arc, command, opts)

cond do
  CommandResult.success?(result) -> {:ok, result.response}
  result.retryable? -> {:temporarily_unavailable, result.correlation_id}
  not result.authorized? -> {:denied, result.authorization_failure_reason}
  result.validation_results != [] -> {:rejected, result.validation_results}
  true -> {:fault, result.correlation_id}
end
```

The synchronous return is a struct, not `{:ok, result}`. Success requires authorization, empty findings and empty exception messages. `nil` means no response; preserve a legitimate `false` or zero. Inspect each finding's `members`, `severity`, `reason`, optional `reason_detail` and `state`; don't parse `message`. A `"constraintViolation"` can identify the constraint in `reason_detail`; on `"concurrencyViolation"` reload before deciding again. Handle unknown reasons. An undecidable availability check is retryable, not an authorization denial. Use correlation to find the logged exception; detailed `exception_messages` and `exception_stack_trace` are hidden by default (`expose_exceptions` is for trusted diagnostics).

Use a verified `%Cratis.Arc.Principal{}` and authorized tenant; direct calls do not authenticate an HTTP request. Defaults are anonymous, no named tenant, a generated correlation UUID, no causation ID and empty metadata. A named tenant selects the Chronicle namespace. Trusted `metadata:` accompanies append causation; don't copy credentials into it. `chronicle:` defaults to the app configuration; override only for a trusted integration, e.g. `chronicle: [client: Dispatch.Chronicle]`.

## Wire input, preflight and deadlines

```elixir
wire = {ReleaseParcel, %{"parcelId" => parcel_id}}
preflight = Arc.execute(Dispatch.Arc, wire, Keyword.put(opts, :validate_only, true))
```

Supply a known module, not a module name derived from arbitrary input. A wire map is cast; a command struct skips casting. Availability runs first, then binding, authorization, app filters and validation. Preflight ends there: no `provide/2`, handler or append, and no promise that a later execute succeeds. For execution pass `wire` and `opts` without `:validate_only`.

`allowed_severity: 2` accepts through warning where severity filtering applies (declared/custom validation and provider/handler findings); the default `-1` accepts nothing. Values are unknown 0, information 1, warning 2, error 3. Never pass an unchecked caller number: direct calls do not clamp it. An accepted finding is removed, not returned as a warning; a provider or handler returning only accepted findings need not have completed the write.

`deadline: System.monotonic_time(:millisecond) + 500` places an absolute deadline in context. Application code must cooperate, e.g. check `Cratis.Arc.Context.expired?(ctx)` before expensive work. It does not interrupt a running handler or undo a write.

Across services POST the JSON object (here `{"parcelId":"P-7"}`) to the published command route, or POST the same body to `<route>/validate`. Plug's optional `x-allowed-severity` accepts integers 0–3 and caps them at 2. Handle transport/authentication failure separately. `CommandResult.status(result)` maps success/retryable/denial/findings/fault to 200/503/403/400/500. `CommandResult.to_wire(result)` emits the envelope including `isSuccess`, a non-nil successful `response` only, and `isRetryable` only when true. In-process `result.events` records successful append returns, not a client payload; it is absent from the envelope. Test accepted and refused calls; check recorded effects, not merely an HTTP status.

## From a LiveView

A Phoenix LiveView screen calls the same pipeline in process through `use Cratis.Arc.LiveView, application: Dispatch.Arc`: command forms, one-shot and live query assigns, identity and availability, with the caller read from the socket. Read [LiveView binding](elixir-liveview.md).

## Shared checks and result construction

Register `config :dispatch, Dispatch.Arc, filters: [Dispatch.ReleaseAccess]`. Filters run in order after the command's own authorization; the first non-`:ok` stops the command. Inspect the descriptor and context, not payload fields:

```elixir
defmodule Dispatch.ReleaseAccess do
  @behaviour Cratis.Arc.Filter
  @impl true
  def on_command(ctx, %{module: Dispatch.Parcels.ReleaseParcel}) do
    if "dispatcher" in ctx.principal.roles, do: :ok, else: {:unauthorized, "Dispatcher required"}
  end
  def on_command(_ctx, _descriptor), do: :ok
end
```

For an ordinary shared rule return `{:error, [Cratis.Arc.Validation.error("Dispatch window closed")]}` instead. Keep entitlement denials distinct from findings. Use the app's availability configuration for availability decisions. For a command-specific trusted lookup use `provide/2` returning `{:ok, %{depot: depot}}`; the handler reads `ctx.provided.depot`.

An adapter needing its own failed result can construct `%Cratis.Arc.CommandResult{correlation_id: ctx.correlation_id, validation_results: findings}` with nonempty findings. An empty struct is successful; return existing failures intact.

## Not supported in this SDK

- No typed execute overload, classified refusal accessor, missing-handler flag or stable result error code. Match the successful response, inspect structured result fields, and diagnose deployment faults via correlation and discovery.
- No injectable scope, global context-values provider, execution runner, response-handler registry, exception-mapper registry or result merge API. Use app configuration/context, command callbacks and explicit result handling. Return known business findings; let unexpected exceptions follow the fault path.
- No automatic cancellation via the deadline. Bound external operations separately and reconcile an unknown write outcome before retrying.
- No nested transaction enlistment, occurrence-receipt command executor, command-returning reactor handoff or recovery/operation-outcome envelope. Keep an atomic decision within one supported append boundary; treat follow-up commands as separate, idempotent work. Do not infer durable completion from a reactor return or reuse correlation as a receipt.
