<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/elixir.md -->
# Concepts in Elixir

## Contents

- Declare
- Event-source identity
- How it travels
- Validation
- Protected values
- Gaps

## Declare

A concept is a module that uses `Cratis.Chronicle.Concept`; it defines a struct with one `value` field, defaulting to the type's zero value (`""`, `0`, `0.0` or `false`). `:type` is required and is one of `:string`, `:integer`, `:float`, `:boolean` or `:uuid` (a UUID held as its string); any other type fails compilation with `ArgumentError`.

```elixir
defmodule MyApp.Customers.CustomerId do
  use Cratis.Chronicle.Concept, type: :uuid, event_source_id: true
end

defmodule MyApp.Customers.CustomerName do
  use Cratis.Chronicle.Concept, type: :string
end

defmodule MyApp.Customers.CustomerRegistered do
  use Cratis.Chronicle.Events.EventType, id: "customer-registered"

  schema do
    field :name, MyApp.Customers.CustomerName
  end
end

defmodule MyApp.Customers.Registration.RegisterCustomer do
  use Cratis.Arc.Command

  schema do
    field :id, MyApp.Customers.CustomerId, key: true, required: true
    field :name, MyApp.Customers.CustomerName, required: true
  end

  def handle(%__MODULE__{name: name}, _ctx),
    do: {:append, %MyApp.Customers.CustomerRegistered{name: name}}
end
```

Construct with `%MyApp.Customers.CustomerName{value: "Ada"}` and read `.value`. A new UUID identity comes from `Cratis.Arc.new_id()`; generation strategies are in `cratis-fundamentals-name-value` (where installed).

## Event-source identity

`event_source_id: true` marks a concept as an event-source identity, mirroring the other SDKs. It does not route events by itself, and it forbids `pii` and `encrypted` on that concept at compile time.

Arc appends a command's events to the event source named by its `key: true` field; a concept there contributes its value as text. Return `{event_source_id, event}` to target another event source.

## How it travels

| Surface | Behavior |
| --- | --- |
| Chronicle events and read models | A concept encodes as its bare value; reading rebuilds the struct when the event or read-model struct's default for that field is the concept struct. |
| Arc commands and queries | Declare the concept module as the field type in `schema`, or in a query's `params:`. Binding casts the wire value to the wrapped type and builds the struct; a value of the wrong type is a `malformedRequest` validation result. |
| Event-source key | A `key: true` concept field supplies its value as the event-source id. |
| Wire, introspection and proxies | The concept travels and is described as its wrapped type; generated TypeScript uses that type (`Guid` for `:uuid`). |
| MongoDB (Arc) | List the field with the concept module in the document's `types:`; it is stored as the wrapped primitive (`:uuid` as a standard binary UUID) and read back as the struct. Without `types:` the field is stored as its value is. |

## Validation

Not supported in this SDK: a concept validator. Put field-level rules in the command's `schema` field options, cross-field rules in the command's `validate/2`, and an invariant the concept owns in a constructor function the concept module defines.

## Protected values

- Personal data: call `pii` (optionally with a description) inside the concept module; every event field of that concept is personal data. Use this concept-level `pii`, not the field-level `Cratis.Chronicle.Compliance.pii/1,2`.
- An operational secret: call `encrypted` inside the concept module. The key scope is `:subject` by default; pass `:namespace` or `:global` to share one key, and an optional description as the second argument.
- A concept cannot declare both `pii` and `encrypted`, and an `event_source_id: true` concept can declare neither; each fails compilation with `ArgumentError`.

## Gaps

- No implicit conversion: construct the struct and read `.value`.
- Edge case, for tooling that inspects types: `CustomerId.__chronicle_concept__(key)` returns the concept's metadata for `:type`, `:event_source_id?`, `:pii` or `:encrypted`.
- Not supported in this SDK: concept-aware Ecto types. Store the wrapped value in an Ecto schema and build the concept when reading it.
