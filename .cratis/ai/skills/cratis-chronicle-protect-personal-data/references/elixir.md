<!-- cratis-ai-managed: skills/cratis-chronicle-protect-personal-data/references/elixir.md -->
# Protect a technician's contact number in Elixir

In a Mix application using `:cratis_chronicle`, supervise `Cratis.Chronicle.Client` with the intended `:connection_string`, `:event_store` and `:namespace`. Register the modules below in `:event_types` and `:read_models` respectively. When using a reducer instead of the embedded projection, register it in `:reducers`. Names are illustrative.

```elixir
defmodule Dispatch.ContactAssigned do
  use Cratis.Chronicle.Events.EventType,
    id: "dispatch-contact-assigned", subject: :technician_id

  schema do
    field :technician_id, :string
    field :phone, :string, pii: "Reach the assigned technician during a repair"
  end
end

defmodule Dispatch.OrderContact do
  use Cratis.Chronicle.ReadModels.ReadModel

  schema do
    field :id, :string
    field :technician_id, :string
    field :phone, :string, pii: "Reach the assigned technician during a repair"
  end
  subject :technician_id

  @impl true
  def define(projection) do
    projection
    |> from(Dispatch.ContactAssigned,
      set: [id: :event_source_id, technician_id: :technician_id, phone: :phone]
    )
  end
end
```

Use opaque order and technician identifiers. The event field declaration infers the subject on append; a nonempty explicit `:subject` wins. If neither supplies a subject, the source ID must identify the person. Populate `technician_id` along with `phone` in the destination; a reducer's default subject field is `:id`, which here identifies an order, not a person.

```elixir
alias Cratis.Chronicle.EventSequences.EventLog
alias Cratis.Chronicle.{Compliance, ReadModels}

opts = [namespace: "disposable-dispatch"]
event = %Dispatch.ContactAssigned{technician_id: technician_id, phone: synthetic_number}
:ok = EventLog.append(order_id, event, opts)
# Alternative when assigning ownership explicitly: EventLog.append(order_id, event, Keyword.put(opts, :subject, technician_id))
{:ok, %Dispatch.OrderContact{phone: ^synthetic_number}} =
  ReadModels.get_instance_by_id(Dispatch.OrderContact, order_id, opts)
```

Run the query after authorization and after the view has caught up. `get/3` is shorthand; absent instances return `{:ok, nil}`. Collection reads (`all` / `get_instances`), `query` and snapshots (`snapshots` / `get_snapshots_by_id`) also take the managed read path. Projection release is server-side: preserve `__subject` and per-field `__subjects` in stored documents. Test two people's fields independently in a shared projection. For a registered reducer, client-side release checks for **direct field PII declarations** on the model and uses its subject field. A concept-only declaration doesn't trigger that check. A missing subject or failed release RPC can leave the original instance unchanged; `{:ok, model}` alone doesn't prove release. Check the registered schemas, ciphertext at rest and expected synthetic value independently; don't log the payload.

## Reusable classifications

`pii: true` omits the optional rationale (empty string). If every use of a value is personal, define its concept once:

```elixir
defmodule Dispatch.ContactNumber do
  use Cratis.Chronicle.Concept, type: :string
  pii "Reach the on-duty technician"
end
```

Use `field :phone, Dispatch.ContactNumber` in the enclosing type's `schema`; a list is `field :contacts, {:list, Dispatch.ContactNumber}`, which classifies each item. Never use a protected contact value as the source ID.

For a retained operational secret instead, declare e.g. `field :signing_secret, :string, encrypted: {:namespace, "Authenticate dispatch callbacks"}` on an event or model. `encrypted: true` defaults to `:subject`; use `:namespace` for a namespace key or `:global` for a global key. A secret concept can similarly declare `encrypted :namespace` inside `use Cratis.Chronicle.Concept`. Details default to empty. None of these confidentiality keys is a subject-erasure key. Combining PII and confidentiality on one leaf, even via a concept, fails schema generation.

## Approved erasure and alternatives

`Compliance.delete_encryption_key(technician_id, opts)` returns `:ok` or `{:error, reason}`. Both key operations take a binary identifier, default to `Cratis.Chronicle.Client` and its namespace, and use that client's store. Set `:client` for a named client. Confirm scope, pause writes and resolve failures rather than claiming success. After approved deletion, query afresh: only the targeted person's previously protected fields should now be empty. An empty value alone does not prove deletion.

Only for a separately approved new lifecycle, call `Compliance.allow_new_encryption_key_for(technician_id, opts)`. It allows future provisioning, not recovery. Handle `{:error, :not_supported}` or other errors without retrying the personal write as plaintext.

For irreversible event-content redaction instead, use `EventLog.redact(sequence_number, reason, opts)` or `EventLog.redact_for_event_source(order_id, reason, [Dispatch.ContactAssigned], opts)`. An empty event-type filter targets all types for that source; set `:event_sequence_id` if not the event log. Neither operation erases a person's key. Keep reasons free of personal values.

## Not supported in this SDK

- Custom compliance metadata provider: use field or concept declarations and inspect the resulting schema.
- Public explicit release of a raw instance or batch: re-query through the authorized managed read path rather than decrypting cached or watch payloads yourself.
- Application event-read option for erased property paths: obtain erasure-aware diagnostics from a service supporting that read; do not infer erasure from blanks or use them as command evidence.
- Client-side causation-retention switch: configure `events.causationPropertyRetention` on the kernel (`Omit` rather than `Retain` for future causation values). Key deletion does not remove historical metadata or downstream copies.
