<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/elixir.md -->
# Generating values in Elixir

## Contents

- Setup
- Self-generating identity
- Generate in the command handler
- Specs
- Values without a Cratis generator
- Keep secrets off the causation chain
- Not supported in this SDK

`MyApp.Devices`, `DeviceId`, `RegisterDevice`, `DeviceRegistered` and `MyApp.Generate` are illustrative names.

## Setup

- An Arc application depends on `cratis_arc`, which brings `cratis_chronicle` and with it `Cratis.Chronicle.Concept`. A Chronicle-only application depends on `cratis_chronicle`.
- The one Cratis generator is `Cratis.Arc.new_id/1` (Arc only), returning a lowercase canonical UUID string: `new_id()` or `new_id(:v4)` is a random version 4 drawn from `:crypto.strong_rand_bytes/1`; `new_id(:v7)` is a time-ordered version 7.
- Every other strategy uses OTP's `:crypto` directly (see Values without a Cratis generator). When your code calls `:crypto`, list `:crypto` in `extra_applications` in `mix.exs` so releases include it.
- Never use `:rand` with its default seed, `Enum.random/1`, `System.unique_integer/1` or a timestamp for identities, codes or secrets: they are predictable. `:rand` is safe only with the `:crypto.rand_seed_s()` state shown below.

## Self-generating identity

There is no generatable contract. By convention the concept module has a `new/0` that wraps a generated value, and call sites use `DeviceId.new()` instead of repeating the strategy.

```elixir
defmodule MyApp.Devices.DeviceId do
  use Cratis.Chronicle.Concept, type: :uuid, event_source_id: true

  def new, do: %__MODULE__{value: Cratis.Arc.new_id()}
end
```

- `%DeviceId{}` alone holds `""`, not a new value; always go through `new/0`.
- Whether the concept is an event-source identity (`event_source_id: true`) is a declaration choice taught by `cratis-fundamentals-concept`; generation is the same either way.
- Without Arc, call `MyApp.Generate.uuid_v4()` from Values without a Cratis generator, and pass `id.value` (a string) to `Cratis.Chronicle.append/3`.
- There is no generation context. A factory whose value depends on the time or tenant takes them as arguments, for example `new(now, tenant)`. Read the time once per command and pass the same instant to every factory, so specs and unit tests can pass fixed values.
- Add a factory only to concepts whose values the application creates; a concept that only carries a caller's reference has none.

## Generate in the command handler

Arc has no generated handler parameter. Leave the identity out of the command's schema, call the factory in `handle/2`, target the event at the new value and return it as the response.

```elixir
defmodule MyApp.Devices.Registration.RegisterDevice do
  use Cratis.Arc.Command

  alias MyApp.Devices.{DeviceId, DeviceRegistered}

  response DeviceId

  schema do
    field :name, :string, required: true
  end

  def handle(%__MODULE__{} = command, _ctx) do
    id = DeviceId.new()
    {:append, {id, %DeviceRegistered{name: command.name}}, id}
  end
end
```

- `handle/2` runs after authorization, validation and `provide/2`, so a rejected command consumes no value.
- `{id, event}` appends the event to that event source; Arc unwraps the concept to its value. Return a list of such tuples to record several events. Only adjacent tuples for the same source append atomically, as one batch; each run is a separate append, in list order, and the first rejection stops the rest. Earlier runs stay stored even though the command fails: in a list targeting A, B, A, the first A event can commit while the last is rejected. Keep each source's events adjacent, and do not rely on one command being atomic across sources. Without the wrap, a command with no `key: true` field is rejected with a `frameworkFailure` result.
- `response DeviceId` types the response as the wrapped primitive in the generated proxy and OpenAPI (a `Guid` in TypeScript); on the wire the concept is its bare value.
- When the caller must know the identity before sending (a retry must reach the same identity, or the client opens the new item immediately), make it an input instead: `field :id, DeviceId, key: true, required: true`. The caller generates it (an Elixir caller with `DeviceId.new()`), the key is the default event source, and Arc validates the UUID and lowercases it.
- There is no freshness guard. A random UUID does not collide in practice; a short or patterned code does, so record it on an event with a Chronicle unique constraint (`cratis-chronicle-constrain-append`) and let the rejection reach the caller as a `constraintViolation`.

## Specs

A generated value cannot be pinned. Run the real pipeline with `Cratis.Arc.Test.CommandScenario`, take the value from the response, and assert its format and that the events went to it.

```elixir
defmodule MyApp.Devices.Registration.ForRegisterDevice.WhenRegistering do
  use Cratis.Arc.Test.CommandScenario,
    application: MyApp.Arc,
    event_types: [MyApp.Devices.DeviceRegistered]

  alias MyApp.Devices.{DeviceId, DeviceRegistered}
  alias MyApp.Devices.Registration.RegisterDevice

  setup_all %{scenario: scenario} do
    scenario = execute(scenario, %RegisterDevice{name: "Pump 4"})
    %DeviceId{value: id} = result(scenario).response
    %{scenario: scenario, id: id}
  end

  test "should respond with a new random identity", %{id: id} do
    should_satisfy(id, &(&1 =~ ~r/\A[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}\z/))
  end

  test "should register the device under that identity", %{scenario: scenario, id: id} do
    should_have_appended(scenario, %DeviceRegistered{name: "Pump 4"}, event_source_id: id)
  end
end
```

- In a spec, `result(scenario).response` is the term `handle/2` returned (here the concept struct); `event_source_id:` compares against the string value.
- Fix the tenant with `execute(scenario, command, tenant: "...")`. There is no scenario clock: assert the exact value of a time- or tenant-dependent factory in a unit test that calls it with fixed arguments.

## Values without a Cratis generator

OTP equivalents for the strategies in the skill's strategy table. Keep the ones you use in one module and call them from concept factories.

```elixir
defmodule MyApp.Generate do
  def uuid_v4 do
    <<a::32, b::16, _::4, c::12, _::2, d::14, e::48>> = :crypto.strong_rand_bytes(16)
    format(<<a::32, b::16, 4::4, c::12, 2::2, d::14, e::48>>)
  end

  # Unix milliseconds, then 74 random bits.
  def uuid_v7 do
    <<ra::12, rb::62, _::6>> = :crypto.strong_rand_bytes(10)
    format(<<System.system_time(:millisecond)::48, 7::4, ra::12, 2::2, rb::62>>)
  end

  # Inclusive on both ends, uniform.
  def integer(min, max) do
    {n, _} = :rand.uniform_s(max - min + 1, :crypto.rand_seed_s())
    min + n - 1
  end

  # Each character drawn uniformly from the distinct characters of `alphabet`.
  def code(size, alphabet) do
    chars = alphabet |> String.graphemes() |> List.to_tuple()

    {picked, _} =
      Enum.map_reduce(1..size, :crypto.rand_seed_s(), fn _, state ->
        {i, state} = :rand.uniform_s(tuple_size(chars), state)
        {elem(chars, i - 1), state}
      end)

    Enum.join(picked)
  end

  defp format(<<a::32, b::16, c::16, d::16, e::48>>) do
    :io_lib.format("~8.16.0b-~4.16.0b-~4.16.0b-~4.16.0b-~12.16.0b", [a, b, c, d, e])
    |> IO.iodata_to_binary()
  end
end
```

| Strategy | Elixir |
| --- | --- |
| Random UUID | `Cratis.Arc.new_id()`; without Arc `uuid_v4()` |
| Time-ordered UUID | `Cratis.Arc.new_id(:v7)` with Arc, otherwise `uuid_v7()`; reveals the creation time and is not ordered within one millisecond |
| ULID or TypeID | Not available: use `uuid_v7()` for a sortable identity and let the concept name the kind |
| NanoID | `code(21, "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_-")` |
| Code people read or type | `code(8, "23456789ABCDEFGHJKMNPQRSTUVWXYZ")` (no look-alikes), backed by a unique constraint |
| Numeric ticket | `integer(100_000, 999_999)` |
| Token, API key, reset link | `:crypto.strong_rand_bytes(32) \|> Base.url_encode64(padding: false)` (43 characters) |
| Bytes as hex or base32 | `Base.encode16(bytes, case: :lower)`; `Base.encode32(bytes, padding: false)` for a seed people type |
| Verifier of a high-entropy token | `:crypto.hash(:sha256, token) \|> Base.encode16(case: :lower)`; never for passwords, PINs or short codes |
| Same input, same identity | Not available as a name-based UUID: use the SHA-256 digest of the canonicalized input as a string identity |
| Reference number with a pattern | Compose `code/2` and `integer/2` segments with a date passed in; there is no pattern language |
| Check digits | Not available: implement the algorithm in the concept module and spec it with known-valid values |

## Keep secrets off the causation chain

Arc records no command field in the causation chain: each append carries the request's correlation id and, for a signed-in caller, the caller's identity. There is no not-audited marker and none is needed. Never put a secret into a causation entry you add yourself (`Cratis.Chronicle.Auditing.CausationManager.add/2` or the append `:causation` option) or into execution `:metadata`. Encrypting stored values belongs to `cratis-chronicle-protect-personal-data`.

## Not supported in this SDK

- Generators other than the v4 and v7 UUIDs of `Cratis.Arc.new_id/1`: ULID, TypeID, name-based UUID, NanoID, random bytes, integer, pattern, check validation and SHA-256. Use the OTP equivalents above.
- Generation context, its default-tenant constant and the generatable contracts. Use a `new/0` factory, or one taking the time and tenant as arguments.
- Generated handler parameters, freshness, captured generated values and their failure types. Generate in `handle/2` and enforce uniqueness of low-entropy codes with a unique constraint.
- Pinning a generated value, allowing generation and fixing the clock in a scenario. Assert the response's format and event source; unit-test factories with fixed arguments.
- The not-audited marker. Not needed: command values never reach the causation chain automatically.
