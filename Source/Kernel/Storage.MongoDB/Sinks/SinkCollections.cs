// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents an implementation of <see cref="ISink"/> for MongoDB.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="SinkCollections"/> class.
/// </remarks>
/// <param name="readModel">The <see cref="ReadModelDefinition"/> the context is for.</param>
/// <param name="database">The <see cref="IMongoDatabase"/> to use.</param>
/// <param name="logger">Optional <see cref="ILogger{T}"/> for logging refused destructive operations.</param>
/// <param name="writes">Optional sink write executor.</param>
/// <param name="generationClaims">Optional generation ownership lookup.</param>
/// <param name="provenance">Optional sink provenance storage.</param>
/// <param name="registeredReadModels">Optional authoritative lookup of registered definitions.</param>
/// <remarks>
/// Every destructive operation - clearing, dropping and renaming - is guarded by <see cref="SinkCollectionGuards"/>, so it only
/// ever touches the collection this sink owns in its current lifecycle phase, and fails loudly otherwise.
/// </remarks>
public class SinkCollections(
    ReadModelDefinition readModel,
    IMongoDatabase database,
    ILogger<SinkCollections>? logger,
    ISinkWrites? writes,
    IGenerationContainerClaims? generationClaims = null,
    ISinkProvenanceStorage? provenance = null,
    IRegisteredReadModels? registeredReadModels = null) : ISinkCollections
{
    const int NamespaceNotFound = 26;
    const int NamespaceExists = 48;
    const int MaxSwapAttempts = 3;

    readonly SinkCollectionNames _names = RegisterCollectionRoles(readModel, database);
    readonly ILogger<SinkCollections> _logger = logger ?? NullLogger<SinkCollections>.Instance;
    volatile ReplayRouting _routing;

    /// <summary>
    /// Initializes a new instance of the <see cref="SinkCollections"/> class using unfenced writes.
    /// </summary>
    /// <param name="readModel">The read model definition.</param>
    /// <param name="database">The destination database.</param>
    /// <param name="logger">The optional diagnostic logger.</param>
    /// <param name="generationClaims">Optional generation ownership lookup.</param>
    /// <param name="registeredReadModels">Optional authoritative lookup of registered definitions.</param>
    public SinkCollections(
        ReadModelDefinition readModel,
        IMongoDatabase database,
        ILogger<SinkCollections>? logger = null,
        IGenerationContainerClaims? generationClaims = null,
        IRegisteredReadModels? registeredReadModels = null)
        : this(readModel, database, logger, UnfencedSinkWrites.Instance, generationClaims, registeredReadModels: registeredReadModels)
    {
    }

    enum ReplayRouting
    {
        Primary = 0,
        Shadow = 1,
        Refused = 2
    }

    /// <inheritdoc/>
    public string PromotingCollectionName => _names.Promoting;

    /// <summary>Gets whether replay admission failed and implicit collection access must be refused.</summary>
    internal bool ReplayWasRefused => _routing == ReplayRouting.Refused;

    string ReplayCollectionName => _names.Replay;

    /// <inheritdoc/>
    public Task EnsureProvenance() => SinkAcquisitionProvenance.Ensure(provenance ?? new SinkProvenanceStorage(database));

    /// <inheritdoc/>
    public async Task BeginReplay(Chronicle.Storage.ReadModels.ReplayContext context)
    {
        await AdmitReplay();
        ResumeValidatedReplay();
        await ClearValidatedReplay();
    }

    /// <inheritdoc/>
    public async Task ResumeReplay(Chronicle.Storage.ReadModels.ReplayContext context)
    {
        await AdmitReplay();
        ResumeValidatedReplay();
    }

    /// <inheritdoc/>
    public async Task EndReplay(Chronicle.Storage.ReadModels.ReplayContext context)
    {
        await AdmitReplay();
        await PromoteValidatedReplay(context);
    }

    /// <inheritdoc/>
    public void AbandonReplay() => _routing = ReplayRouting.Primary;

    /// <inheritdoc/>
    public Task PrepareInitialRun() => Clear(GetCollection(), _routing == ReplayRouting.Shadow);

    /// <inheritdoc/>
    public async Task Remove(ReadModelContainerName collectionName)
    {
        SinkProvenanceNames.EnsureNotReserved(collectionName.Value);
        Guard(SinkCollectionOperation.Drop, collectionName.Value, () => SinkCollectionGuards.ThrowIfCannotRemove(_names, collectionName.Value));
        await GuardGenerations(SinkCollectionOperation.Drop, collectionName.Value);
        var id = await CollectionUuid(collectionName.Value);
        var collectionNames = await (await database.ListCollectionNamesAsync()).ToListAsync();
        if (collectionNames.Contains(collectionName.Value))
        {
            await database.DropCollectionAsync(collectionName);
        }

        var ledger = new AppliedLedger(database);
        await Forget(ledger, id);

        // A revert collection pruned after a replay belongs to a read model that lives on.
        if (string.Equals(collectionName.Value, _names.Primary, StringComparison.Ordinal))
        {
            await ledger.ForgetEarlierReleaseRows(readModel.Identifier);
        }

        await ledger.ForgetDroppedCollections();
    }

    /// <inheritdoc/>
    public IMongoCollection<BsonDocument> GetCollection() => _routing switch
    {
        ReplayRouting.Refused => throw ReplayNotAdmitted(),
        ReplayRouting.Shadow => database.GetCollection<BsonDocument>(ReplayCollectionName),
        _ => database.GetCollection<BsonDocument>(_names.Primary)
    };

    /// <inheritdoc/>
    public IMongoCollection<BsonDocument> GetCollection(string collectionName)
    {
        SinkProvenanceNames.EnsureNotReserved(collectionName);
        return database.GetCollection<BsonDocument>(collectionName);
    }

    /// <summary>Disables implicit collection routing until a replay or live window is explicitly opened.</summary>
    internal void RefuseReplay() => _routing = ReplayRouting.Refused;

    /// <summary>Reopens the shadow after ownership has been checked for this transition.</summary>
    internal void ResumeValidatedReplay() => _routing = ReplayRouting.Shadow;

    /// <summary>Clears the admitted shadow when beginning a fresh replay.</summary>
    /// <returns>A task that completes when the shadow is ready.</returns>
    internal async Task ClearValidatedReplay()
    {
        // A promotion that was cut short between claiming the replay collection and renaming it into
        // place leaves the claimed collection behind. It belongs to a replay that is being superseded,
        // and left there it would make this replay's own claim fail.
        await DropIfExists(PromotingCollectionName);

        // Clear what this replay owns: the replay shadow. Should the mode have been changed underneath this call, the
        // collection resolved would be the primary, and the guard refuses rather than wiping the live read model.
        await Clear(GetCollection(), isReplaying: true);
    }

    /// <summary>
    /// Promotes the replay after its collection ownership has been checked for this transition.
    /// </summary>
    /// <param name="context">The context for the replay.</param>
    /// <returns>A task that completes when promotion ends.</returns>
    /// <exception cref="SinkCollectionOperationRefused">Earlier replay admission failed.</exception>
    internal async Task PromoteValidatedReplay(Chronicle.Storage.ReadModels.ReplayContext context)
    {
        if (ReplayWasRefused) throw ReplayNotAdmitted();

        // Ending a replay is sent to every silo, and every silo holds its own sink for the read model.
        // Whatever happens to the swap, this sink must stop writing to the replay collection: a sink left
        // in replay mode keeps sending every live change to a collection nothing reads, with no error to
        // show for it (#4296).
        try
        {
            SinkProvenanceNames.EnsureNotReserved(context.RevertContainerName.Value);
            await PromoteReplayCollection(context);
        }
        finally
        {
            AbandonReplay();
        }
    }

    /// <summary>
    /// Refuses a replay if its shadow or promotion name is already owned by another read model.
    /// </summary>
    /// <returns>A task that completes when ownership has been checked.</returns>
    internal async Task EnsureReplayNamesAreOwned()
    {
        if (registeredReadModels is null) return;

        // Exactly one definitions read per transition, never on the write path.
        var registered = await registeredReadModels.GetAll();
        try
        {
            SinkCollectionGuards.ThrowIfReplayNamesBelongToAnotherReadModel(_names, readModel.Identifier, registered);
        }
        catch (SinkCollectionOperationRefused exception)
        {
            _logger.SinkCollectionOperationRefused(exception.Operation, exception.Collection, readModel.Identifier, exception);
            throw;
        }
    }

    static SinkCollectionNames RegisterCollectionRoles(ReadModelDefinition definition, IMongoDatabase database)
    {
        SinkProvenanceNames.EnsureNotReserved(definition.ContainerName);
        var names = SinkCollectionNames.For(definition.ContainerName);
        MongoDBCollectionClassification.Register(database, names.Primary, MongoDBCollectionClassification.ReadModel);
        MongoDBCollectionClassification.Register(database, names.Replay, MongoDBCollectionClassification.ReadModel);
        MongoDBCollectionClassification.Register(database, names.Promoting, MongoDBCollectionClassification.ReadModel);
        return names;
    }

    static bool IsNamespaceConflict(MongoCommandException exception) =>
        exception.Code is NamespaceNotFound or NamespaceExists;

    async Task PromoteReplayCollection(Chronicle.Storage.ReadModels.ReplayContext context)
    {
        // Only perform the rename swap when the replay collection contains documents. If the
        // replay produced zero writes (e.g. the job's PrepareSteps observed no keys yet because
        // the event index hadn't caught up), renaming main → revert without a populated
        // replacement would wipe the existing read model — turning a transient race into
        // permanent data loss. Leaving main untouched in that case correctly treats the empty
        // replay as a no-op.
        if (!await CollectionHasDocuments(ReplayCollectionName))
        {
            if (await UnfinishedPromotion() is { } unfinished)
            {
                await SwapIntoPlace(context, unfinished);
                return;
            }

            await DropIfExists(ReplayCollectionName);
            return;
        }

        Guard(SinkCollectionOperation.Rename, _names.Primary, () => SinkCollectionGuards.ThrowIfCannotMovePrimaryAside(_names, context.RevertContainerName));

        if (!await TryClaimReplayCollection())
        {
            return;
        }

        await SwapIntoPlace(context, await CollectionUuid(PromotingCollectionName));
    }

    /// <summary>
    /// Finds a claimed collection whose promotion stopped after the read model was moved aside. Writers refuse to write
    /// while it is like that, so the promotion has to be finished.
    /// </summary>
    /// <returns>The UUID of the claimed collection, or null when there is nothing to finish.</returns>
    async Task<BsonValue?> UnfinishedPromotion()
    {
        if (await CollectionExists(ReplayCollectionName) || await CollectionExists(_names.Primary))
        {
            return null;
        }

        var claimed = await CollectionUuid(PromotingCollectionName);
        if (claimed is null)
        {
            return null;
        }

        // Give a promoter that is still running the time to finish.
        for (var poll = 0; poll < 10; poll++)
        {
            await Task.Delay(50);
            if (await CollectionExists(_names.Primary) || !claimed.Equals(await CollectionUuid(PromotingCollectionName)))
            {
                return null;
            }
        }

        return claimed;
    }

    async Task SwapIntoPlace(Chronicle.Storage.ReadModels.ReplayContext context, BsonValue? claimed)
    {
        Guard(SinkCollectionOperation.Rename, _names.Primary, () => SinkCollectionGuards.ThrowIfCannotMovePrimaryAside(_names, context.RevertContainerName));
        var revert = context.RevertContainerName.Value;

        try
        {
            // A writer can create the read model between the two renames; what it wrote is then moved aside too.
            for (var attempt = 0; attempt < MaxSwapAttempts; attempt++)
            {
                var state = await PromotionState();
                if (IsPromoted(state, claimed))
                {
                    return;
                }

                if (state.PrimaryExists && !await TryMovePrimaryAside(revert))
                {
                    break;
                }

                if (await TryMoveClaimedIntoPlace(claimed))
                {
                    return;
                }
            }

            if (IsPromoted(await PromotionState(), claimed))
            {
                return;
            }

            Guard(SinkCollectionOperation.Rename, revert, () => throw new SinkCollectionOperationRefused(
                SinkCollectionOperation.Rename,
                revert,
                $"the revert collection '{revert}' already exists; start a new replay"));
        }
        catch
        {
            // Hand the replay back so that a later end of the replay can still promote it - but only when the
            // promoting collection is still the one this promotion claimed, never another replay's. A refused
            // hand-back is logged by the guard; the failure that got us here is the one rethrown.
            try
            {
                await ThrowIfPromotingCollectionChanged(claimed);
                await Rename(PromotingCollectionName, ReplayCollectionName);
            }
            catch (SinkCollectionOperationRefused)
            {
            }

            throw;
        }
    }

    Task<CollectionState> PromotionState() => CollectionIdentity.GetState(database, _names.Primary, PromotingCollectionName);

    bool IsPromoted(CollectionState state, BsonValue? claimed) => claimed?.Equals(state.PrimaryId) == true;

    async Task<bool> TryMovePrimaryAside(string revert)
    {
        try
        {
            await Rename(_names.Primary, revert);
        }
        catch (MongoCommandException exception) when (IsNamespaceConflict(exception))
        {
            // Gone means another silo moved it aside; existing means the revert name is taken.
            return exception.Code == NamespaceNotFound;
        }

        return true;
    }

    async Task<bool> TryMoveClaimedIntoPlace(BsonValue? claimed)
    {
        // Another silo finishing the same promotion takes the claimed collection with it.
        if (IsPromoted(await PromotionState(), claimed))
        {
            return true;
        }

        try
        {
            await ThrowIfPromotingCollectionChanged(claimed);
            await Rename(PromotingCollectionName, _names.Primary);
        }
        catch (MongoCommandException exception) when (exception.Code == NamespaceExists)
        {
            return false;
        }
        catch (Exception exception) when (exception is SinkCollectionOperationRefused or MongoCommandException { Code: NamespaceNotFound })
        {
            // The other silo can also finish between the check above and the rename; the claimed collection is then gone.
            if (!IsPromoted(await PromotionState(), claimed))
            {
                throw;
            }
        }

        return true;
    }

    async Task ThrowIfPromotingCollectionChanged(BsonValue? claimed)
    {
        var current = await CollectionUuid(PromotingCollectionName);
        Guard(SinkCollectionOperation.Rename, PromotingCollectionName, () => SinkCollectionGuards.ThrowIfPromotingCollectionChanged(_names, claimed, current));
    }

    async Task Clear(IMongoCollection<BsonDocument> collection, bool isReplaying)
    {
        var name = collection.CollectionNamespace.CollectionName;
        Guard(SinkCollectionOperation.Clear, name, () => SinkCollectionGuards.ThrowIfCannotClear(_names, isReplaying, name));
        await GuardGenerations(SinkCollectionOperation.Clear, name);

        // Positions go before the documents, so that a clear that stops half way never leaves one hiding an event,
        // and again after them for what was written in between.
        var ledger = new AppliedLedger(database);
        var id = await CollectionUuid(name);
        await Forget(ledger, id);
        await ledger.ForgetEarlierReleaseRows(readModel.Identifier);
        await (writes ?? UnfencedSinkWrites.Instance).DeleteMany(collection, FilterDefinition<BsonDocument>.Empty);
        await Forget(ledger, id);
    }

    async Task Rename(string source, string target)
    {
        SinkProvenanceNames.EnsureNotReserved(source);
        SinkProvenanceNames.EnsureNotReserved(target);
        await GuardGenerations(SinkCollectionOperation.Rename, source);
        await GuardGenerations(SinkCollectionOperation.Rename, target);
        await database.RenameCollectionAsync(source, target);
    }

    SinkCollectionOperationRefused ReplayNotAdmitted() =>
        new(SinkCollectionOperation.Replay, ReplayCollectionName, "replay collection ownership was not established");

    async Task AdmitReplay()
    {
        try
        {
            await EnsureReplayNamesAreOwned();
        }
        catch
        {
            AbandonReplay();
            throw;
        }
    }

    async Task GuardGenerations(SinkCollectionOperation operation, string collection)
    {
        if (generationClaims is not null)
        {
            var claims = await generationClaims.For(collection);
            Guard(operation, collection, () => SinkCollectionGuards.ThrowIfGenerationProtected(operation, collection, _names.Primary, claims));
        }
    }

    void Guard(SinkCollectionOperation operation, string collection, Action guard)
    {
        try
        {
            guard();
        }
        catch (SinkCollectionOperationRefused exception)
        {
            _logger.SinkCollectionOperationRefused(operation, collection, readModel.Identifier, exception);
            throw;
        }
    }

    /// <summary>
    /// Claims the replay collection for promotion by renaming it aside. A rename is atomic, so when
    /// several silos end the same replay at once exactly one of them wins the claim and performs the
    /// swap; the others find the replay collection gone and leave the read model to it. Without the
    /// claim, two silos could each move the main collection aside, and the second would move away the
    /// collection the first had just promoted.
    /// </summary>
    /// <returns>True when this call claimed the replay collection and must promote it.</returns>
    async Task<bool> TryClaimReplayCollection()
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                await Rename(ReplayCollectionName, PromotingCollectionName);
                return true;
            }
            catch (MongoCommandException exception) when (IsNamespaceConflict(exception))
            {
                if (!await CollectionExists(ReplayCollectionName))
                {
                    // Another silo claimed it first and is promoting it.
                    return false;
                }

                // The replay collection is still here, so what is in the way is a claimed collection a
                // cut-short promotion left behind. It is older than this replay - drop it and claim again.
                await DropIfExists(PromotingCollectionName);
            }
        }

        return false;
    }

    async Task<bool> CollectionExists(string name)
    {
        var filter = new BsonDocument("name", name);
        var names = await (await database.ListCollectionNamesAsync(new ListCollectionNamesOptions { Filter = filter })).ToListAsync();
        return names.Count > 0;
    }

    Task<BsonValue?> CollectionUuid(string name) => CollectionIdentity.Of(database, name);

    async Task Forget(AppliedLedger ledger, BsonValue? collection)
    {
        // Without a UUID no position can have been recorded.
        if (collection is not null)
        {
            await ledger.Forget(collection);
        }
    }

    async Task<bool> CollectionHasDocuments(string name) =>
        await CollectionExists(name) &&
        await database.GetCollection<BsonDocument>(name).Find(FilterDefinition<BsonDocument>.Empty).Limit(1).AnyAsync();

    async Task DropIfExists(string name)
    {
        Guard(SinkCollectionOperation.Drop, name, () => SinkCollectionGuards.ThrowIfCannotDropDuringReplay(_names, name));
        await GuardGenerations(SinkCollectionOperation.Drop, name);
        if (await CollectionExists(name))
        {
            var id = await CollectionUuid(name);
            await database.DropCollectionAsync(name);
            await Forget(new AppliedLedger(database), id);
        }
    }
}
