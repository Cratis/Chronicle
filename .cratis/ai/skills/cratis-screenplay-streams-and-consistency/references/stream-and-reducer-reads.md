<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/stream-and-reducer-reads.md -->
# Stream-scoped and reducer protected reads (ESM v75)

Use this when a command decides from state that lives on one declared stream, or from a view built by a reducer. Everything here needs the root `command reads protected` preamble; without it the same source keeps the `PLAY0271`/`PLAY0268` refusals.

Status: Screenplay `main` implements this (docs in `commands.md`, `interoperability.md`, `diagnostics.md`; schema `esm-v75.schema.json`). The governing record, decision 0195, still reads `status: proposed` with acceptance pending in `main` at the time of writing. Say "implemented, decision 0195 not yet accepted" until the record changes.

## Version

A model moves to ESM v75 only when a protected read uses a stream or reducer, or a read model declares a stream. A model with only ordinary protected reads keeps its earlier version and bytes. Readers at v74 and earlier refuse the new members.

## Read one stream

The command names one source, one stream kind and the stream id, under `reads`:

```play excerpt
reads RecordedPayment
  stream Payment.Transactions
    streamId = invoiceId
```

- For a composite stream id, nest a bare `streamId` with one `<part> = <source>` line per declared part.
- The instance key (`by`, or the command identifier) is separate from the stream id.
- The selected stream decides which facts the decision sees and which later facts conflict. Values and conflicts are isolated per stream.
- A projection that qualifies as an ordinary protected view can also be read with a stream clause.
- A read of all streams, or a stream route that disagrees with the view or with a producer of its handled events, is refused.

## Declare a per-stream read model

A read model folded from one stream declares `stream Source.Stream` in its body, with no stream id. The model is then passive (no `passive` line needed): a command must read it with the same stream clause, and a query or screen cannot return it.

```play excerpt
readmodel RecordedPayment
  stream Payment.Transactions
```

## Read a reducer

A view built by exactly one reducer with no `from` filter can be read by key, with no stream clause. A fact the reducer handles can conflict whatever stream produced it. A host still supplies the reducer body.

| Reducer shape | Result |
| --- | --- |
| no `from` | admitted |
| any reducer `from` | refused, `reducer-filters` |
| `from <Source>.<Stream>`, a stream clause on the read, or a per-stream read model | refused, `stream-reducer` |
| no handled events | refused, `empty-handled-set` |
| more than one builder, or a projection and a reducer | refused, `reducer` |

## New PLAY0781 reasons

| Reason | Fix |
| --- | --- |
| `stream-scope-required` | A per-stream model needs a `stream <Source>.<Stream>` route on the read. |
| `all-streams` | Select one stream kind. |
| `stream-id-required` | Supply the scalar `streamId`, or every named part. |
| `stream-scope-mismatch` | Use one source and stream kind across the read, the model and the producers of its events. |
| `reducer-filters` | Remove the reducer's `from`, or read another view. |
| `stream-reducer` | Use an unfiltered reducer with a key-only read, or a stream-scoped projection. |
| `reducer-dependencies` | Published for parity; Screenplay cannot declare reducer dependencies, so it is unreachable. |

Hosts must tolerate reason values they do not know.

## Still refused

Stream-scoped reducers, joins, children, `every`/`all`, payload keys, composite keys, singleton views, generated, optional or collection keys, and `optional`, `advisory` and `via query` reads.

## Arc realization

Decision 0195 states that a renderer targeting Arc emits `CratisReadProtection` `On` and, for stream shapes, the `[EventSource<T>]` and `[EventStreamId]` routing attributes (ARCCHR0037 otherwise). That sentence comes from the decision record, which is not yet accepted; check the Stage renderer before relying on it.
