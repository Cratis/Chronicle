<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/references/elixir.md -->
# Elixir: execute a counter command

Use Elixir 1.18 or later. The Hex package is `cratis_arc`. For a configured Plug application and test kernel, download the latest source release from the [Arc.Elixir Releases page](https://github.com/Cratis/Arc.Elixir/releases/latest) and open its `Samples/plug` directory. The sample resolves Arc from that source tree.

```sh
mix deps.get
mix test test/counters_test.exs
```

`Counters.Counting.IncrementCounter` uses `Cratis.Arc.Command`, marks `:id` as its key and returns `{:append, %Counters.CounterIncremented{by: by}}` from `handle/2`. In the sample's test case `arc` is the scenario supplied by `Cratis.Arc.Test.Case`:

```elixir
id = Cratis.Arc.new_id()
result = Cratis.Arc.Test.execute(arc, {Counters.Counting.IncrementCounter, %{"id" => id, "by" => 3}})
Cratis.Arc.Test.assert_success(result)
Cratis.Arc.Test.assert_appended(arc, %Counters.CounterIncremented{by: 3}, event_source_id: id)
```

An increment of 1000 fails the sample's validation. Check `Cratis.Arc.Test.assert_invalid(result, :by)` and `Cratis.Arc.Test.refute_appended(arc, Counters.CounterIncremented)`, not just whether `handle/2` returns a tuple. This path doesn't establish production connectivity.
