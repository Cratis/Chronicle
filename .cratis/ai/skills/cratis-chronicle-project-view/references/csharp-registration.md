<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp-registration.md -->
# Register a projection and set its options in C#


## Definition diagnostics

| Signal | Cause | Fix |
| --- | --- | --- |
| `DuplicatePropertyInProjection` while a fluent definition is built | One `From`, `Join`, `FromEvery` or composite-key block defines the same read-model property or dictionary entry twice | One operation per property in each block |
| CHR0042 (warning) at build | A property is written both locally and by a join. The joined value is re-applied after local mappings and always wins, so the local write cannot reset it once a joined event exists | Give each fact its own property and derive the outcome from both. Suppress only when the join is meant to keep the property fresh |
| A client log warning that remove via join at the root is not supported; nothing is removed | `RemovedWithJoin` declared at the root. The client drops it from the definition it sends, so the kernel never sees it | `RemovedWith` at the root; `RemovedWithJoin` only in a child scope |

## Projection-level options

| Need | Attribute on the read model | Fluent builder |
|---|---|---|
| Read another event sequence than the event log | `[EventSequence("name")]` (`Cratis.Chronicle.EventSequences`) | `.FromEventSequence("name")` |
| Compute on read, store nothing; key must be the event source id | `[Passive]` (`Cratis.Chronicle.ReadModels`) | `.Passive()` |
| Mark the definition non-rewindable; does not block observer replay | `[NotRewindable]` | `.NotRewindable()` |
| Stable projection id | `[Projection("orders")]` (`Cratis.Chronicle.Projections`) | same attribute on the projection class |
| Named sink | `[Sink("reporting")]` (`Cratis.Chronicle.Sinks`) | same attribute on the read model |
| Container (collection or table) name | not supported as an attribute | `.ContainerName("orders")` |
| Initial values for a new instance | not supported as an attribute | `.WithInitialValues(() => new Order(...))` |
| No AutoMap | `[NoAutoMap]` on the type, or on one member | `.NoAutoMap()`; `.AutoMap()` re-enables it in a nested scope |
| Leave a member to the query that serves the model | `[NotProjected]` on the member | not applicable: do not map it |

**Source sequence.** Without an explicit sequence a projection reads the event log, unless its source event types carry `[EventStore]`. Model-bound and fluent projections then read the named store's inbox, or stay on the event log when the named store is the client's own. An explicit sequence turns the inference off: `[EventLog]` (`Cratis.Chronicle.EventSequences`) on a model-bound read model selects the event log, and `[EventSequence]` or `FromEventSequence` selects the named sequence. While the sequence is inferred, source event types naming more than one event store are rejected with `MultipleEventStoresDefined`; with an explicit sequence that runtime check does not run, but the analyzers still fail the build for mixed origins (CHR0010 model-bound, CHR0011 fluent; CHR0009 reducers, CHR0008 reactors, all errors). Split such a projection into one per event store.

Label a projection or read model with `[Cratis.Chronicle.Tag("shipping")]` or `[Cratis.Chronicle.Tags("shipping", "operations")]` for discovery, not event filtering.

For an active typed projection that must handle a specific event generation, set `options.EventGenerationDelivery = Cratis.Chronicle.Observation.EventGenerationDelivery.Pinned` in the client options and map the CLR event type for that generation. All clauses must agree on one generation per event type. Compatibility delivery is the default; passive and wildcard definitions retain it.

A passive read folds only the events of the event source whose id equals the requested key; registration and specs still pass when the declaration needs more than that. Do not combine `[Passive]` with:

- **A redirected root key (`key:`, `UsingKey`):** a read by the redirected key reaches no events and returns an empty result, not an error.
- **A join:** the joined event belongs to another event source, so the fold never reads it as an event of its own. The joined values are looked up only when one of the requested source's events sets the joined property, and only from the latest joined event appended before that event. A joined event appended after the last such event is not applied. The result therefore depends on append order: complete in one order, joined properties left at their defaults in the other, and a later change to the joined source does not show.
- **Events from other sources:** they are not read.

Materialise such a view instead. `[Passive]` alone does not make a type a projection; it needs at least one mapping attribute. `[Projection(eventSequence: ...)]` configures fluent projections only; a model-bound read model uses `[EventSequence]`. `[Passive]` together with `[Sink]` is an analyzer error, because a passive read model has no sink.

Chronicle has no synchronous projection: an append does not wait for a stored read model to be updated, so a read made right after it may still return the earlier state, and "immediate projection" means a passive read, computed from events at read time. To decide how a caller reads its own write, see `references/eventual-consistency.md` in `cratis-platform-deliver-slice`.

## Registration and identity

- Automatic discovery submits model-bound read models and `IProjectionFor<T>` definitions on connect. A full set retires omitted projections owned by that application without deleting sink data. By default that covers only projections the same registrant registered since the kernel activated the event store, so one dropped across a kernel restart stays registered; the opt-in kernel setting `registration.claimBasedRetirement` covers those too. Runtime registration and discovery batches with local build failures are partial and retire nothing.
- The default projection id is the fully qualified type name of the read model (model-bound) or of the projection class (fluent). Put `[Projection("id")]` on it before renaming or moving the type, using the previous id, so the kernel keeps treating it as the same projection.
- Two local projections cannot share an id; registration fails naming the id and both owners.
- Runtime registration for a type that discovery cannot see: `await eventStore.Projections.Register<Order>()` (model-bound) or `await eventStore.Projections.Register<Order>(builder => builder.From<OrderPlaced>(), id)` (callback-defined).
- Registration is not catch-up. For history-changing mappings, check Workbench replay progress or recommendations under the kernel’s `definitionEvolution` policy. If a retired projection shared the successor’s container, check the recommendation to rebuild that container from the successor alone.
- Release version: the client registers projections under `ChronicleOptions.SoftwareVersion`, which the version guard compares. It defaults to the entry assembly's informational version, so stamp each release with a real `<Version>` in the build. A project that never sets one reports `1.0.0`, which gives no protection, and the client logs a startup warning. To override, set `options.SoftwareVersion` in code or, when registered with `AddCratisChronicle`, the configuration key `Cratis:Chronicle:SoftwareVersion`, or the environment variable `Cratis__Chronicle__SoftwareVersion`. Pre-release versions sort before their release (`2.4.0-rc.1` < `2.4.0`).
- Check `eventStore.Registration.IsSuccess` and `IsRegistering` before relying on startup registration. Inspect `Failures` for artifacts that did not register and `Failure` for an error that stopped the run. One failed definition does not roll back successful ones; fix local build failures before retrying.

- A read model's container name is fixed once it is registered. A registration that gives the same read model another container name, also one differing only in case, is refused, and none of the read models in that registration are changed. The usual cause is a client with a different naming policy: use one naming policy and one container mapping in every client of an event store. To move a read model on purpose, coordinate every client and direct reader, update its definition explicitly (saving the read model in the Workbench does this), deploy matching clients, then rebuild. The explicit update changes routing only; it moves no data.
