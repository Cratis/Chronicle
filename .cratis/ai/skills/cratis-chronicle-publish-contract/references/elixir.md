<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/elixir.md -->
# Publish a contract in Elixir

## Contents

- Register and publish
- Register and verify the destination feed
- Consume the inbox
- Discoverable alternative
- Other integrations
- Not supported in this SDK

## Register and publish

Names are illustrative. Include `:cratis_chronicle` in the Mix application dependencies. Share the contract module between services; do not share the private inspection schema just to route the public fact.

```elixir
defmodule ParcelCleared do
  use Cratis.Chronicle.Events.EventType, id: "parcel-cleared", public: true
  schema do
    field :station, :string
  end
end
```

Generation defaults to 1. The type registration is public if any registered generation declares `public: true`; otherwise visibility is unspecified, **not private**. Keep internal details out of the outbox regardless of whether the kernel would accept the write.

In the producer supervision tree, include this child (with `kernel_url` supplied by configuration). In the consumer service use the same contract and namespace but `name: :tracking` and `event_store: "tracking"`. Wait for registration in both stores.

```elixir
{Cratis.Chronicle.Client, name: :dispatch, connection_string: kernel_url,
 event_store: "dispatch", namespace: "operations", event_types: [ParcelCleared]}
```

```elixir
alias Cratis.Chronicle.EventSequences.EventLog

:ok = EventLog.append(parcel_id, %ParcelCleared{station: "north"},
  client: :dispatch, event_sequence_id: "outbox")
```

Omitting the sequence selects `event-log`, which rejects public types. For several publications under one parcel key use `EventLog.append_many(parcel_id, facts, client: :dispatch, event_sequence_id: "outbox")`; a visibility rejection fails the batch. A separate event-log append is not atomic with publication. Handle errors rather than assuming the write succeeded; reconcile uncertain writes before retrying.

## Register and verify the destination feed

```elixir
alias Cratis.Chronicle.EventStoreSubscriptions, as: Feeds
alias Cratis.Chronicle.EventStoreSubscriptions.DefinitionBuilder, as: Filter

target = [client: :tracking]
:ok = Feeds.subscribe("cleared-parcels", "dispatch", &Filter.with_event_type(&1, ParcelCleared), target)
{:ok, definitions} = Feeds.get_all(target)
```

Reuse the ID to update the definition. Inspect `id`, `source_event_store` and `event_types`; the latter contains the ID and generation from each selected module. Pipe additional modules through `Filter.with_event_type/2` for a union. Only when every known type belongs in the feed, use `Feeds.subscribe("dispatch-feed", "dispatch", target)`: an empty builder expands to the configured or discovered types at registration, not all future types.

```elixir
{:ok, published} = EventLog.get_from_sequence_number(0,
  client: :dispatch, event_sequence_id: "outbox", event_source_id: parcel_id)
{:ok, received} = EventLog.get_from_sequence_number(0,
  client: :tracking, event_sequence_id: "inbox-dispatch", event_source_id: parcel_id)
```

In a disposable store, poll the second read to a deadline. Compare key, contract ID and payload; leave the type filter off so unexpected inspection data is visible. The sequence operations default to the client's namespace; `namespace: "operations"` overrides it for a read or append, not for subscription registration. For teardown use `:ok = Feeds.unsubscribe("cleared-parcels", target)`; removal does not erase delivered rows.

## Consume the inbox

Reactors and reducers in this SDK always observe `event-log`; they have no sequence option and never see forwarded contracts. Consume the inbox with a read model (or declarative projection) that names it:

```elixir
defmodule Tracking.ParcelStatus do
  use Cratis.Chronicle.ReadModels.ReadModel, event_sequence: "inbox-dispatch"

  schema do
    field :id, :string
    field :station, :string
  end

  @impl true
  def define(projection),
    do: projection |> from(ParcelCleared, set: [id: :event_source_id, station: :station])
end
```

List it under `read_models:` on the `:tracking` client or let artifact discovery find it. Verify its state for the parcel separately from the inbox row: a row with no state change points to the consumer, not to forwarding.

## Discoverable alternative

Instead of the imperative call, put this module in the destination application:

```elixir
defmodule Tracking.ClearedFeed do
  use Cratis.Chronicle.EventStoreSubscriptions.Subscription,
    id: "cleared-parcels", source_event_store: "dispatch"

  @impl true
  def define(builder), do: Cratis.Chronicle.EventStoreSubscriptions.DefinitionBuilder.with_event_type(builder, ParcelCleared)
end
```

Set `event_store_subscriptions: [Tracking.ClearedFeed]` on the destination client or let artifact discovery find it. The client registrar installs the definitions on registration. Removing an automatically registered feed permanently requires removing it from discovery as well. `source_event_store` is required; the ID defaults to the module name, so specify it to survive renames. Omitting `define/1` leaves the broad selection. `Feeds.discover(target)` builds definitions without sending them. For application-managed registration use `Feeds.register(Tracking.ClearedFeed, target)` or `Feeds.register_discovered(target)` for the group, not another imperative feed.

## Other integrations

To push events to an HTTP receiver, register an external service the kernel may call, or turn external data into events, read [webhooks, external services and captures](elixir-integrations.md) only when asked for one of those.

## Not supported in this SDK

- Explicit private visibility: use a producer that can register private types when kernel rejection is required; `public: false` does not enforce it.
- Reactors and reducers observing an inbox: they always read the event log. Consume the inbox with a read model or projection declared with `event_sequence: "inbox-dispatch"`, or poll `EventLog.get_from_sequence_number/2` on the inbox; for side-effecting handling use a consumer service in an SDK that can select the inbox.
- Origin-inferred routing and observer source-store overrides: register a destination subscription and name `inbox-dispatch` explicitly on the read model, projection or read.
- Event-target projections/reducers and output overrides: publish an explicit public fact to the outbox. For change-only publication, use a publisher that supports event targets.
- Keyed append-once: retain a business occurrence ID and deduplicate downstream effects; ordinary append does not suppress retries.
- Raw-ID selection, named tag/audience filters and generation delivery pins: select modules for compatible delivery. A module generation is not a pin. If recipient isolation or a fixed generation is required, provision the filtered or pinned definition with a capable client; do not register a broader replacement from Elixir.
