<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/references/elixir.md -->
# Elixir: prove a command in the owning Mix application

Use `:cratis_arc` in the server's `mix.exs` dependencies and run `mix deps.get`. `:cratis_arc` brings in `:cratis_chronicle`, `:plug` and `:jason`, which the example uses; add only the HTTP server adapter the service runs. Keep the existing Plug-compatible HTTP server. For the append below, supervise the configured `Cratis.Chronicle.Client` before the Arc application and start the HTTP listener after Arc. In tests start Arc but leave the external client and listener off.

## Bind the command

```elixir
defmodule Counters.Arc do
  use Cratis.Arc.Application, otp_app: :counters
end

defmodule Counters.CounterId do
  use Cratis.Chronicle.Concept, type: :uuid, event_source_id: true
end

defmodule Counters.CounterIncremented do
  use Cratis.Chronicle.Events.EventType, id: "counters-counter-incremented"
  schema do
    field :by, :integer
  end
end

defmodule Counters.Counting.IncrementCounter do
  use Cratis.Arc.Command

  schema do
    field :id, Counters.CounterId, key: true, required: true
    field :by, :integer, required: true, min: 1, max: 100
  end

  def handle(%__MODULE__{by: by}, _ctx), do: {:append, %Counters.CounterIncremented{by: by}}
end
```

Arc scans the configured OTP app; if you replace discovery with `artifacts:`, include the command there. The key selects the event source. In `Counters.Router`, mount `plug Cratis.Arc.Plug, application: Counters.Arc` before Plug.Router's `:match` and `:dispatch`. Unmatched requests continue down the pipeline. With the default `api` prefix and one leading module segment skipped, this command takes `POST /api/counting/increment-counter`.

## Exercise the pipeline and HTTP contract

```elixir
defmodule CountersTest do
  use Cratis.Arc.Test.Case,
    application: Counters.Arc, configure: true, event_types: [Counters.CounterIncremented]

  alias Counters.Counting.IncrementCounter
  alias Cratis.Arc.Test, as: ArcTest

  test "increments the selected counter", %{arc: arc} do
    id = Cratis.Arc.new_id()
    result = ArcTest.execute(arc, {IncrementCounter, %{"id" => id, "by" => 3}})
    ArcTest.assert_success(result)
    ArcTest.assert_appended(arc, %Counters.CounterIncremented{by: 3}, event_source_id: id)
  end

  test "rejects an out-of-range increment", %{arc: arc} do
    result = ArcTest.execute(arc, {IncrementCounter, %{"id" => Cratis.Arc.new_id(), "by" => 101}})
    ArcTest.assert_invalid(result, :by)
    ArcTest.refute_appended(arc, Counters.CounterIncremented)
  end

  test "serves the same command through Plug" do
    route = "/api/counting/increment-counter"
    body = %{"id" => Cratis.Arc.new_id(), "by" => 2}
    post = fn path, payload ->
      Plug.Test.conn(:post, path, Jason.encode!(payload))
      |> Plug.Conn.put_req_header("content-type", "application/json")
      |> Counters.Router.call(Counters.Router.init([]))
    end

    ok = post.(route, body)
    assert ok.status == 200
    assert %{"isSuccess" => true} = Jason.decode!(ok.resp_body)

    bad = post.(route, %{body | "by" => 101})
    assert bad.status == 400
    assert %{"isValid" => false, "validationResults" => errors} = Jason.decode!(bad.resp_body)
    assert Enum.any?(errors, &("by" in &1["members"]))
  end
end
```

Run `mix test`. `configure: true` points the application used by Plug at the scenario client; keep that case non-async. For a policy-protected command pass `principal: ArcTest.principal("operator", ["operator"])` to `execute` with the roles your policy requires. For HTTP, send credentials accepted by the service's authentication handler. A 404 calls for checking discovery, route settings and plug order; a 403 is an authorization failure, not a missing command.

For preflight only, POST the same JSON to the command route suffixed with `/validate`: it authorizes and validates without handling. A successful append-only command need not return a `response` field. When testing a deployed service, repeat the HTTP assertions against its real address; the router test does not exercise a listener.

## Not supported in this SDK

- Inferring durable production storage from `isSuccess` or `assert_appended` in a scenario: read the event back independently from the configured Chronicle store and namespace for that event-source ID. Use `cratis-chronicle-select-client` for client selection.
