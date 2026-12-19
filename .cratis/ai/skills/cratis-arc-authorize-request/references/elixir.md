<!-- cratis-ai-managed: skills/cratis-arc-authorize-request/references/elixir.md -->
# Enforce admission at the server in Elixir

Names below are illustrative. Run a credential-verifying plug before the Arc plug. By default `Cratis.Arc.Authentication.FromAssigns` reads a `%Cratis.Arc.Principal{}` from `conn.assigns.arc_principal`, or builds one from `current_scope.user` or `current_user` with an `:id` and optional `:roles`. Never populate those assigns from an unverified request field.

## Declare the requirement

Inside a module using `Cratis.Arc.Command` or `Cratis.Arc.ReadModel`, write `authorize :authenticated` to require sign-in. Without a declaration the operation is open. Use one declaration: repeated module declarations replace rather than accumulate. For example, to require **both** an allowed role and ownership on a command:

```elixir
authorize roles: ["dispatcher", "supervisor"], policy: :owns_shift
```

Either listed role satisfies the role test. Both `roles:` (nonempty) and `policy:` imply sign-in; `authenticated: true` is the keyword form for sign-in alone. For explicit public access use `allow_anonymous()` alone: `allow_anonymous: true` in a requirement bypasses its other tests, not independent filters.

Declare roles your application owns as modules: `defmodule MyApp.Roles.Dispatcher do @moduledoc "Dispatches shifts." use Cratis.Arc.Role, carries: [MyApp.Roles.Supervisor] end` (`name:` pins the claim value, `operator_only: true` limits who may assign it) and write `authorize roles: [MyApp.Roles.Dispatcher]`; modules and names mix. The application's `roles:` option declares a role without a module. The roles and what each operation requires are at `GET /.cratis/authorization`.

A read-model declaration is the baseline. Put the override in the options of the query, for example `query :pending, authorize: [roles: ["supervisor"]] do ... end` or `query :status, allow_anonymous: true do ... end`. The override **replaces** the baseline. `observe` accepts the same options for an observable query.

## Decide from a resource

Register the policy by its exact atom in application configuration:

```elixir
config :roster, Roster.Arc, policies: [owns_shift: Roster.OwnsShift]
```

```elixir
defmodule Roster.OwnsShift do
  @behaviour Cratis.Arc.Policy

  @impl true
  def authorize?(ctx, %Roster.ReleaseShift{shift_id: key}) when not is_nil(key) do
    case Roster.Shifts.fetch_owner(ctx.tenant, key) do
      {:ok, owner} when not is_nil(owner) -> owner == ctx.principal.id
      _ -> false
    end
  end

  def authorize?(_ctx, _subject), do: false
end
```

`fetch_owner/2` is an application lookup, not an Arc API. A command policy sees the bound command, before filters, validation, `provide/2` and handling. A query policy sees the atom `:query`, **not** arguments or rows. Return a boolean, not an error tuple (tuples are truthy). An unknown policy denies access. Test a valid command through the pipeline with an anonymous caller, a signed-in non-owner and an allowed owner; inspect `result.authorized?` and verify denial caused no write.

## Apply a shared gate

Register `config :roster, Roster.Arc, filters: [Roster.StaffOnly]`. This example requires staff on every command and query in that application, including explicitly public ones:

```elixir
defmodule Roster.StaffOnly do
  @behaviour Cratis.Arc.Filter
  def on_command(ctx, _descriptor), do: check(ctx)
  def on_query(ctx, _descriptor, _query), do: check(ctx)

  defp check(ctx) do
    if ctx.principal.authenticated? and "staff" in ctx.principal.roles,
      do: :ok,
      else: {:unauthorized, "Staff access required"}
  end
end
```

Both callbacks are optional. For a narrower gate, match the descriptor's `namespace` and return `:ok` elsewhere. Filters run in configuration order after the declaration passes; the first non-`:ok` stops the chain. Use `{:unauthorized, reason}` for denial rather than a validation error.

## Supply a trusted principal

For custom verification configure `authentication: [Roster.TokenHandler]` on the Arc application. Each `Cratis.Arc.Authentication.authenticate/1` implementation receives the connection: `{:authenticated, principal}` wins, `:failed` ends the chain with a generic 401, `:anonymous` tries the next handler (anonymous if none recognize the request). For `Cratis.Arc.Authentication.MicrosoftIdentityPlatform`, enable `trust_forwarded_identity_headers: true` only behind an unavoidable authenticating ingress that strips and replaces client-supplied identity headers; otherwise use verified signed forwarding, not raw headers.

For an internal job, supply the least-privileged principal per call, e.g. `Cratis.Arc.execute(Roster.Arc, command, principal: worker)` where trusted job code constructs `worker = Cratis.Arc.Principal.new("roster-worker", "Roster worker", roles: ["staff"])`. Do not let external callers choose this identity. The normal declarations and filters still apply.

In a policy, filter or handler read `ctx.principal`: `id`, `name`, `authenticated?`, `roles`, `claims` (a map) and `actor`. `Cratis.Arc.Principal.in_any_role?(principal, ["dispatcher", "supervisor"])` tests roles. In a delegated session the principal is the represented user and decides what the request may do; `Cratis.Arc.Principal.acted_on_behalf_of?(principal)` is true and `Cratis.Arc.Principal.actor(principal)` is who is acting, whose roles are never merged in. Arc's role checks use the represented principal only. Record the actor for attribution, and when a rule concerns the person acting, check the actor explicitly and deny when it is absent, e.g. `actor = Cratis.Arc.Principal.actor(principal); actor != nil and Cratis.Arc.Principal.in_any_role?(actor, ["support"])`. The actor is a principal with its own `roles`. `Cratis.Arc.Principal.anonymous()` is the caller when nothing authenticated.

## Not supported in this SDK

- **Undeclared-operation fallback evaluator, per-operation authentication schemes, guest named policies:** declare requirements explicitly; use a shared filter for an application baseline or guest-aware decision. Enforce credential source in the authenticating host. Protect non-Arc routes separately.
- **Recorded-state policy helper or request-receipt timestamp in policy context:** perform a fail-closed application lookup as above; capture trusted ingress time yourself if needed. Enforce write-time invariants at the write boundary.
- **Automatic row narrowing:** constrain the data query by the verified caller before counting, sorting or paging.
- **Per-emission verdict hook and state-aware emission guard:** do not depend on admission for continuing access. For revocable data use authorized one-shot reads or a delivery path that checks authoritative access before each disclosure.
- **Credential scope ceiling or approval handoff:** verify the exact credential scope at a trusted gate in addition to product authorization; route approval-required actions through a separate approval workflow before dispatch.
- **Ambient system-actor scope or automatic reactor role grant:** dispatch explicitly with a trusted principal rather than assuming a background caller inherits roles.
- **Resource-free requirement opt-in:** binding can fail before a command policy runs. Enforce credential requirements at ingress independently of binding.
