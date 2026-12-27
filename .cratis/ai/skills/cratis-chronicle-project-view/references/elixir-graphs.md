<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/elixir-graphs.md -->
# Graph projections

Use a graph for relationship queries rather than joining materialized views. Define `Person` and `Group` with `use Cratis.Chronicle.Graphs.Node` and struct keys `person_id` and `group_id`. Define `Membership` with `use Cratis.Chronicle.Graphs.Edge, type: "MEMBER_OF"` and `defstruct membership_id: ""`. With those modules and the events in scope:

```elixir
defmodule Organization do
  use Cratis.Chronicle.Graphs.Graph

  node Person, key: :person_id do
    from PersonRegistered, key: :person_id
    removed_with PersonRemoved, key: :person_id, detach: true
  end

  node Group, key: :group_id do
    from GroupCreated, key: :group_id
  end

  edge Membership, source: Person, target: Group, identified_by: :membership_id do
    from MemberAdded, source_key: :person_id, target_key: :group_id, identity: :membership_id
    removed_with MemberRemoved,
      source_key: :person_id, target_key: :group_id, identity: :membership_id
  end
end
```

Without `identified_by:` there is one edge per type and endpoint pair. A node’s `detach: true` removes its incident edges; removing an identified edge removes only the named identity. Register `graphs: [Organization]` on `Cratis.Chronicle.Client`. Deploy a Neo4j sink on the kernel for the default `:neo4j`, or use `default_graph_sink_type_id: :in_memory_graph` in tests. The document sink option does not select a graph sink.

In ExUnit, build the registration with `Cratis.Chronicle.Graphs.DefinitionBuilder.projection_definition(Organization)`. Match the `:Graph` registration field: its `"MEMBER_OF"` edge’s `:From` and `:RemovedWith` mappings should have the same three paths in `:SourceKey`, `:TargetKey` and `:Identity`. Assert the `"Person"` removal has `:Detach` set to `true`. Exercise the real sink separately by removing one of two parallel edges and then detaching the node.


Inside a node block use `from PersonRenamed, key: :person_id, update_only: true, set: [name: :name]` to avoid creating a missing person. Node and edge mappings accept `set:`, `add:`, `subtract:`, `increment:`, `decrement:`, `count:` and `clear:`. For example, `set: [updated: {:event_context, :occurred}, active: {:value, true}]` reads context and writes a constant; declare the destination properties on the element struct.

## Graph views

```elixir
defmodule GroupSummary do
  use Cratis.Chronicle.Graphs.View, root: Group
  property :id, source: :group_id
  edge_property :membership_id
end

defmodule PersonGroups do
  use Cratis.Chronicle.Graphs.View, root: Person
  property :person_id
  relation :groups, Membership, view: GroupSummary, cardinality: :many, direction: :outgoing
end
```

Declare `view GroupSummary` and `view PersonGroups` inside `Organization`. Use `:one` for a single related object and `:incoming` to follow the edge in reverse. Views are compile-time checked only; they are not sent to the kernel and this client has no graph read side yet.
