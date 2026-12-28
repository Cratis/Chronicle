<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/reducers-graphs-sinks.md -->
# Reducers, graphs and sinks

## Contents

- Reducers
- Graphs
- Graph projections
- Graph queries
- Sinks

Names in the examples are illustrative.

## Reducers

`reducer <Name> => <ReadModel>` builds a read model by folding each event into the previous state with code. Use it only when "previous state plus this event" cannot be said with projection operations.

```play excerpt
reducer OdometerReducer => Odometer
  on TripLogged
    file <path to the reducer source>
```

- One `on <Event>` rule per event. Every rule needs a `file` or a fenced code body; mixing rules with and without bodies is an error (`PLAY0398`).
- The instance is always keyed by the event's event source id. A reducer has no key option; when the view is keyed differently, use a projection.
- The body receives the state before the event (absent for the first event), the event, the key, the tenant, when the event occurred and its sequence number, and returns the next state.
- `from <Source>` or `from <Source>.<Stream>` restricts the reducer to events stored for that event source type or stream.
- A reducer body is opaque: specifications cannot run through it unless the host supplies the body. Host body syntax depends on the render target.

## Graphs

A `graph` is a read model of nodes and edges for questions about paths and relationships rather than the latest keyed document. Declare it in the slice that owns it; at the application root it is a syntax error.

```play excerpt
graph Assignments
  node Vehicle
    id    VehicleId key
    plate String
  node Driver
    id   DriverId key
    name String
  edge DrivenBy source Vehicle target Driver
```

- `node <Name>` declares a node type; mark its identity `key`.
- `edge <Name> source <Node> target <Node>` declares a directed edge type; it may carry properties on indented lines.
- A graph accepts `description`, `documentation`, a navigation `file` and `sink <Name>`.

## Graph projections

```play excerpt
projection AssignmentsProjection => graph Assignments
  node Vehicle
    from VehicleAdded key $eventSourceId
      plate = plate
  node Driver
    from DriverAssigned key driverId
      name = driverName
  edge DrivenBy
    from DriverAssigned source $eventSourceId target driverId
    remove with DriverUnassigned source $eventSourceId target driverId
```

- A node handler needs `key`; an edge handler needs `source` and `target`. Add `identified by <expr>` when two nodes may have several edges of the same type.
- A node key, edge source, target or identity, or property mapping of the wrong type is refused (`PLAY0273`), although older compilers accept it. Map a property of the right type or change the declared type. The rule includes a property filled only because the event has one with the same name: a read model skips such a mismatch, a graph refuses it.
- `every` applies common mappings on each `from` in the same node block.
- `remove with` removes a node by `key` or an edge by `source`, `target` and `identified by` if declared. Add `detach` to node removal to delete incident edges; without it they can dangle (`PLAY0870`). Do not use `detach` on edge removal.
- Put `foreach <collection>` after the event on `from` or `remove with` to run once for each item of a top-level list of composites. `<collection>.<property>` reads the current item; other expressions read the event. An absent or empty list does nothing.
- `children`, `nested`, `join`, `all`, `clear with`, `variant` and projection-level `key`, `sequence` or automap settings are refused in a graph projection (`PLAY0872`).

## Graph queries

A query reads a graph by naming it after its result and describing a pattern. The result is an ordinary read model.

```play excerpt
query DriversOf => DriverRow[] graph Assignments
  filter vehicleId VehicleId
  match vehicle:Vehicle -link:DrivenBy-> driver:Driver
  where vehicle.id = $vehicleId
  return
    driverId = driver.id
    name     = driver.name
```

- `match` is a path of `alias:Label` nodes with `-alias:TYPE->` (outgoing) or `<-alias:TYPE-` (incoming) steps. `optional match` follows a path that may be absent; what it returns goes to optional properties.
- `where` joins equality tests with `and`, comparing a node or edge property with a `$argument` or a literal. In a graph query, `filter` declares an argument for the pattern; it does not automatically narrow a same-named result property.
- `return` assigns every required result property. `<property> = collect <root> -TYPE-> <alias>:<Label>` assigns a composite list or optional composite using properties of the reached node or edge (use `<-TYPE-` for an incoming edge).
- Collecting queries match just the root node, without hops or `optional match`; scalar returns come from that root. Each collect follows exactly one edge and cannot nest another collect. A condition on the collected node selects roots, not the children returned; a condition on the collected edge is refused. Lists return one row per edge; an optional composite takes the first or is absent.
- Variable-length paths, `or`, ranges, functions and aggregates are not available (`PLAY0885`).
- A graph query shares its slice's query name space. Naming it like an ordinary query of the same slice is `PLAY1232` (error); rename one. From ESM v79 a graph query, like a performed query, has an operation identity, so an `agents` entry can expose it.

## Sinks

A sink names where read models or graphs are stored. Every application has one implicit default sink for read models and one for graphs, so most models declare none.

```play excerpt
sink Reporting for readmodels
sink Network for graphs
```

- Declare a named sink once at the application root, then choose it with a bare `sink <Name>` line inside the read model or graph.
- In a read model, `sink <Name>` is the directive only when `<Name>` is a declared sink spelled exactly as declared. Otherwise the line stays a property named `sink` of type `<Name>`, and the read model stays in the default sink. A spelling that differs only in case warns (PLAY0939): fix the spelling, or write `@sink <Type>` when you really mean a property. In a graph every `sink` line is the directive, and naming an undeclared sink is error PLAY0933.
- A sink stores one kind only (PLAY0934). Sink names are compared ignoring case only for uniqueness (PLAY0932) and in deployment configuration, never when a read model selects a sink.
- A `passive` read model is never materialized, so naming a sink on it is error PLAY0935.
- The deployment maps each sink name to actual storage; the model only names it.
- A sink is realization metadata, not part of the executable semantic model. Adding, moving or removing a `sink` line leaves the ESM bytes and revision unchanged, and binding reports it as information PLAY0270. A compilation exposes the choices beside the ESM as `Sinks`, `ReadModelSinks` and `GraphSinks`; a renderer or cache keyed on the ESM revision must include those in its hashed input, or a sink move will not re-render.

Use a named sink when a view belongs in a separate store, for example a reporting database.

### Stores and event models

The language has no store or event-model declaration; do not invent one. Map backend store scope onto existing constructs (Screenplay decision 0212, "Backend store scope is the application boundary"):

- One Screenplay application is one event store and one event model. `eventsource` and `stream` route events inside that one event log; they do not select a store.
- A separate document store is a named sink: `sink <Name> for readmodels` or `sink <Name> for graphs`. A sink never holds events.
- A separate event store or event model is a separate application, reached through public events declared `from "<store>"` (Translate slices inbound, public-event projections outbound; see `cratis-screenplay-model-translation`, profile `cratis/screenplay`).
- A command that appends to two event stores cannot be expressed: one application is one event store. Source generation does not detect that case as such. `GEN0062` reports backend-scope provenance that `.play` cannot express (the fact is partially lowered); `GEN0063` reports distinct scoped occurrences that would erase to the same emitted name and kind, and omits them. There is no `PLAY` diagnostic for it. Split the work into one command per application, connected by a public event.
