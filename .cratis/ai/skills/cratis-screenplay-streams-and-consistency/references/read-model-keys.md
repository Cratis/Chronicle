<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/read-model-keys.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Read-model keys: one id, flat parts or a composite-typed key

A read model's key says which instance a lookup or projection reaches. It is not a stream
identity and not an atomic decision point: choose it after the streams, and keep invariants
in constraints and commands.

## Choose the shape

| Business shape | Key | Why |
| --- | --- | --- |
| The view is one entity's state | One natural `key` property (default) | The event source usually supplies it. For a Stage-rendered protected read, name the key `id`. |
| Independent coordinates identify the view (resource and period, plant and field), read by filtering on some parts or by all parts | Several flat `key` properties | Each part keeps its name and type; a list narrows by any part with equality filters |
| One value object already identifies the entity everywhere (it is also a command or event value) | One `key` property whose type is a composite `type` | Projections use a typed `key TypeName` block |

A read model has exactly one of the two composite shapes: mixing flat parts with a
composite-typed key is PLAY0660, though one application may hold read models of both.
Do not concatenate parts into a string id to avoid a composite key, and do not invent a
composite type only to carry flat parts: both hide the identity the model should state.

## What flat parts do and do not do

- **Equality is per part**, in any order. Uuid parts compare as ordinal text with no case
  folding, so write one spelling of each uuid in events, fixtures and query arguments.
- **A projection names every part** in an untyped `key` block on each root `from` and
  `remove with`. The parts come from the event payload; they need not match the event
  source. `remove with` deletes one instance and a later `from` recreates it.
- **A composite key does not enforce uniqueness.** Two events can still claim the same
  part values; use a `unique` constraint over the same properties when the store must
  refuse the duplicate (`references/consistency-and-concurrency.md`).
- **Lookups.** An optional single-instance query names every part in a `by` block; a list
  uses equality filters. A command or reaction that must read the view by parts is refused
  (PLAY0271, PLAY0781 reason `by-parts`, or PLAY0268 for a producing reaction), so decide on a stream
  the command owns instead, or restructure the read. Do not drop the read to bind.
- **Limits.** Joins, `children`, `nested`, `every`, `all`, `variant` and reducers on the
  composite-keyed view are PLAY0268. Check the exact shape against the target
  renderer before promising delivery. Avoid decimal parts: `1.0` and `1.00`
  can split into two instances on replay.
  Semantic Host support does not imply specification-executor support for
  multi-part keys. Check target admission with the `cratis-stage-render-slice` skill (in `cratis/stage`).

Use [cratis-screenplay-declare-slice](../../cratis-screenplay-declare-slice/SKILL.md) for projection syntax.
