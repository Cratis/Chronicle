<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/elixir.md -->
# Availability in Arc for Elixir

Arc for Elixir enforces availability natively with audiences, blocks, gates and suspension. Not supported in this SDK: Stage rendering of Screenplay declarations. Write the model's availability as Elixir declarations by hand and keep them in step with the model. Names below are illustrative.

## Map the model to declarations

Name a definition module in the availability configuration of the Arc application (`availability: [definition: ..., audience_source: ..., suspension_source: ..., pubsub: ...]`).

| Model | Elixir |
| --- | --- |
| `audience Plus` | `audience "Plus", "<description>"` in a module that has `use Cratis.Arc.Availability.Definition` |
| `availability Paid` with its lines | `block "Paid", "<description>", for: [...], not: ..., with: ..., when: ...` |
| A gate on a module, feature or slice | `scope "MyApp.Fleet", with: "Paid"` (the same options), covering everything below the namespace |
| A gate on a command or read model | `available for: ..., not: ..., with: ..., when: ...` in the command or read model module |
| A gate on one query | the `available:` option of `query` or `observe` |
| `provide <name> ...` | `value "<name>", MyApp.SomeValue`, where the module implements `value(ambient)` |

- `for:` takes an audience or a list, and one listed audience is enough. `not:` takes an audience or a list, and none may be held. `with:` takes a block or a list, and every block must hold.
- Every option and every `available` line must hold. A model `for A and B` is two `available for:` lines or a block; an `or` across `and` groups has no direct form in these options.
- `when:` takes data from `Cratis.Arc.Availability.Condition` (`is_true`, `equal`, `not_equal`, `member?`, `not_member?`, `greater_than`, `at_least`, `less_than`, `at_most`, combined with `all` and `any`), or a module that implements that behaviour (`evaluate/1`, `description/0`).
- A condition path drops the `$context.` prefix: `tenant`, `identity.user`, `arguments.<name>` (the request input by its camelCase wire name, for a command and a query alike) and `<value>.<path>` of a provided value.

```elixir
defmodule MyApp.Fleet.Vessels.DockVessel do
  use Cratis.Arc.Command
  available for: ["Plus", "Admin"], not: "Incident"
  available when: Cratis.Arc.Availability.Condition.equal("vessel.package", "Plus")
end
```

## Provided values

A value provider gets `ambient` with `"tenant"`, `"identity"` and `"arguments"`, and returns `{:ok, value}`, `:absent` or `{:error, reason}`. It replaces `from host`, `from query` and code sources: read the store yourself, keyed by `ambient["arguments"]["<name>"]`.

- An absent value is unknown, so the gate refuses with `NotAvailable`. `required: true` on `value` is recorded in the manifest only; it does not turn absence into a retryable error as a C# host does.
- `{:error, reason}` is never a denial: the request gets a retryable error (`503`).

## Runtime

- Implement `Cratis.Arc.Availability.AudienceSource` (`grants(subject)`) and `Cratis.Arc.Availability.SuspensionSource` (`suspended()`, returning module, feature, slice or part paths). `Cratis.Arc.Availability.Memory` serves specifications and samples (`grant/2`, `withdraw/2`, `suspend/1`, `resume/1`).
- Call `Cratis.Arc.Availability.changed/1` when grants or suspensions change; open sessions decide again, on every node when `:pubsub` is configured.
- The host serves `/.cratis/availability` with `part` and `arguments`. Use the command module name or `Module.QueryName` for a query; prefer the generated proxy's `part`. With availability configured the host also serves `/.cratis/availability/model` under `:introspection`; overrides travel per request in `x-cratis-availability-overrides` (there is no overrides route).
- In LiveView, wrap content in `Cratis.Arc.LiveView.Availability.available` (with `socket`, `command` or `query`, `arguments`, `version`), or ask `Cratis.Arc.LiveView.available?/3`. Hiding is presentation; the server still refuses.

Host wiring belongs to `cratis-arc-host-application`.
