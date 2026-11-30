<!-- cratis-ai-managed: skills/cratis-chronicle-evolve-event/references/deployed-readers.md -->
# Check compatibility while old readers stay deployed

Use this one-off rollout check only when generation-one consumers must keep reading as the new writer goes live. Reuse an existing hosted compatibility suite if this is a standing public contract. For the ordinary rename, the migration spec in [the skill](../SKILL.md) is enough.

Use `Cratis.Chronicle.Testing` in the test project only. Compile the original generation-one `AuthorRegistered` unchanged in a test-support project named `GenerationOne`. Give the project reference an alias: `<ProjectReference Include="../GenerationOne/GenerationOne.csproj" Aliases="v1" />`. At the start of the test file, before other imports, write `extern alias v1;` then `using V1Registration = v1::Library.Features.Authors.Registration.AuthorRegistered;`.

Import `Cratis.Chronicle`, `Cratis.Chronicle.Testing`, `Cratis.Chronicle.Events`, `Cratis.Chronicle.Observation`, `Cratis.Chronicle.Projections.ModelBound`, `Cratis.Chronicle.Registrations`, `Library.Features.Authors` and `Library.Features.Authors.Registration`. Keep both projections in the test assembly. Add a test-only field that records the generation reaching the old projection, separately from its business fields:

```csharp
[FromEvent<AuthorRegistered>]
public record CurrentAuthor(AuthorId Id, string DisplayName);

[FromEvent<AuthorRegisteredV1>]
public record PreviousAuthor(
    AuthorId Id,
    string Name,
    [SetFromContext<AuthorRegisteredV1>("EventType.Generation.Value")] uint DeliveredGeneration);
```

Use a disposable development kernel. Append an original event before connecting the upgraded client:

```csharp
var legacyOptions = ChronicleOptions.FromDevelopmentConnectionString();
using var legacy = new ChronicleClient(legacyOptions, new InMemoryClientArtifactsProvider
{
    EventTypes = [typeof(V1Registration)]
});
var storeName = $"library-{Guid.NewGuid():N}";
var oldAuthorId = AuthorId.New();
var oldStore = await legacy.GetEventStore(storeName, "migration-test");
if (!(await oldStore.WaitForRegistration()).IsSuccess)
    throw new InvalidOperationException("Legacy client registration failed");
var first = await oldStore.EventLog.Append(oldAuthorId, new V1Registration("Aster"));
if (!first.IsSuccess) throw new InvalidOperationException("Generation-one append failed");

var updatedOptions = ChronicleOptions.FromDevelopmentConnectionString();
updatedOptions.EventGenerationDelivery = EventGenerationDelivery.Pinned;
using var updated = new ChronicleClient(updatedOptions, new InMemoryClientArtifactsProvider
{
    EventTypes = [typeof(AuthorRegisteredV1), typeof(AuthorRegistered)],
    EventTypeMigrators = [typeof(AuthorRegisteredMigration)],
    ModelBoundProjections = [typeof(CurrentAuthor), typeof(PreviousAuthor)]
});
```

1. Get `var store = await updated.GetEventStore(storeName, "migration-test");` and require `WaitForRegistration()` to succeed. Check the two registered projection observers in that scope (for example, `cratis chronicle observers show <observer-id> --event-store <store> --namespace <namespace> -o json` reports `eventTypes` as `<event-type-id>+<generation>`). Require the same event type ID pinned to generation one for `PreviousAuthor` and generation two for `CurrentAuthor`. A registered pin is not evidence of delivery.
2. Append `new AuthorRegistered("Birch")` for a fresh `var newAuthorId = AuthorId.New();` and check acceptance. Read `await store.ReadModels.GetInstanceById<PreviousAuthor>(newAuthorId.Value)` until it exists; assert `DeliveredGeneration == 1` independently of `Name == "Birch"`. A stored event queried by type ID alone does not prove what the projection received.
3. Read `await store.ReadModels.GetInstanceById<CurrentAuthor>(oldAuthorId.Value)` and assert `DisplayName == "Aster"`. Bound both reads to 30 seconds; fail on timeout rather than inferring that registration or migration failed.

If the deployed reader is a replayable PDL projection, save its definition with `GenerationDelivery = Pinned` while V1 is the latest registered generation. Register V2 and append a V2 event without resaving the declaration. Replay from the beginning and check the V1 field mapping against both an originally V1 event and the V2 event. Check the persisted definition’s resolved generation as well as the output.
