<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/elixir.md -->
# Name the identity that owns the events

For a Chronicle-backed Arc command use a concept module for the key:

```elixir
defmodule Library.Authors.AuthorId do
  use Cratis.Chronicle.Concept, type: :uuid, event_source_id: true
end
```

Use the module as the type of the Arc command schema's key field. In a command spec, submit a scalar UUID and verify that the append addresses that ID. If it does not, check the schema field type and the command's event-source lookup instead of placing the key in the payload. Keep changeable names on the event, never in the immutable event source ID.
