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

    readonly SinkCollectionNames _names = RegisterCollectionRoles(readModel, database);
    readonly ILogger<SinkCollections> _logger = logger ?? NullLogger<SinkCollections>.Instance;
    readonly Lock _formatLock = new();
    readonly HashSet<string> _warnedOfDates = [];
    volatile ReplayRouting _routing;
    TimeOfDayFormat? _primaryFormat;
    TimeOfDayFormat? _replayFormat;
    int _formatVersion;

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

    /// <summary>Gets the format containers this sink creates hold times of day in. Dates unless set.</summary>
    internal TimeOfDayFormat RequestedFormat { get; init; }

    /// <summary>Gets whether the current route leads to the read model itself, not to a replay shadow or nowhere.</summary>
    internal bool RoutesToPrimary => _routing == ReplayRouting.Primary;

    /// <summary>Gets the format of the container currently routed to, or null if it has to be resolved.</summary>
    internal TimeOfDayFormat? KnownFormat
    {
        get
        {
            var route = _routing;
            if (route == ReplayRouting.Refused) return null;

            lock (_formatLock)
            {
                return KnownFormatFor(route);
            }
        }
    }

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
    public void AbandonReplay() => RouteTo(ReplayRouting.Primary);

    /// <inheritdoc/>
    public async Task PrepareInitialRun()
    {
        await Clear(GetCollection(), _routing == ReplayRouting.Shadow);
        await new AppliedLedger(database).Clear(readModel.Identifier);
    }

    /// <inheritdoc/>
    public async Task Remove(ReadModelContainerName collectionName)
    {
        SinkProvenanceNames.EnsureNotReserved(collectionName.Value);
        Guard(SinkCollectionOperation.Drop, collectionName.Value, () => SinkCollectionGuards.ThrowIfCannotRemove(_names, collectionName.Value));
        await GuardGenerations(SinkCollectionOperation.Drop, collectionName.Value);
        var collectionNames = await (await database.ListCollectionNamesAsync()).ToListAsync();
        if (collectionNames.Contains(collectionName.Value))
        {
            try
            {
                await database.DropCollectionAsync(collectionName);
            }
            finally
            {
                ForgetFormat();
            }
        }

        // A revert collection pruned after a replay belongs to a read model that lives on, and still needs its positions to refuse a redelivery.
        if (string.Equals(collectionName.Value, _names.Primary, StringComparison.Ordinal))
        {
            await new AppliedLedger(database).Clear(readModel.Identifier);
        }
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
    internal void RefuseReplay() => RouteTo(ReplayRouting.Refused);

    /// <summary>Reopens the shadow after ownership has been checked for this transition.</summary>
    internal void ResumeValidatedReplay() => RouteTo(ReplayRouting.Shadow);

    /// <summary>
    /// Gets the format the container currently routed to holds times of day in, asking the server only when it is not known.
    /// </summary>
    /// <returns>The format of that container, even if the route changes while it is being looked up.</returns>
    /// <exception cref="SinkCollectionOperationRefused">Earlier replay admission failed.</exception>
    /// <exception cref="IncompleteTextTimeContainer">The container has only one of the validator and the reserved index.</exception>
    /// <remarks>A missing container is created when text is requested, and left missing when dates are.</remarks>
    internal ValueTask<TimeOfDayFormat> ResolveFormat()
    {
        var route = _routing;
        if (route == ReplayRouting.Refused) throw ReplayNotAdmitted();

        return ResolveFormatOf(route, createMissing: true);
    }

    /// <summary>
    /// Gets the format the read model itself holds times of day in, wherever the current route leads.
    /// </summary>
    /// <param name="createMissing">Whether to create a missing container when text is requested.</param>
    /// <returns>The format; the requested one when the container is missing and not created.</returns>
    /// <exception cref="IncompleteTextTimeContainer">The container has only one of the validator and the reserved index.</exception>
    /// <remarks>
    /// Only a write may create it: during a promotion the read model is missing for a moment, and a container created by a read
    /// would make the promotion fail.
    /// </remarks>
    internal ValueTask<TimeOfDayFormat> ResolvePrimaryFormat(bool createMissing) => ResolveFormatOf(ReplayRouting.Primary, createMissing);

    /// <summary>Forgets the known formats, because a container may have been replaced or a write was refused.</summary>
    internal void ForgetFormat()
    {
        lock (_formatLock)
        {
            _primaryFormat = null;
            _replayFormat = null;
            _formatVersion++;
        }
    }

    /// <summary>Forgets that a container holds dates when text is requested, because another server may have replaced it.</summary>
    internal void ForgetDatesWhenTextIsRequested()
    {
        if (RequestedFormat != TimeOfDayFormat.Text) return;

        lock (_formatLock)
        {
            if (_primaryFormat == TimeOfDayFormat.Date || _replayFormat == TimeOfDayFormat.Date) ForgetFormat();
        }
    }

    /// <summary>
    /// Finishes a promotion that a server left behind after it had moved the primary collection aside, before anything
    /// creates an empty primary collection in its place (#7293).
    /// </summary>
    /// <returns>True when there was a promotion to finish; false when nothing was done.</returns>
    /// <remarks>
    /// Nothing has checked who owns the replay names when a read model is first used, so the promoting collection may be
    /// another read model's own. It is left alone then, and the refusal is logged.
    /// </remarks>
    internal async Task<bool> FinishInterruptedPromotion()
    {
        if (!await IsPromotionInterrupted()) return false;

        try
        {
            await EnsureReplayNamesAreOwned();
        }
        catch (SinkCollectionOperationRefused)
        {
            return false;
        }

        await PublishInterruptedPromotion();
        return true;
    }

    /// <summary>Clears the admitted shadow when beginning a fresh replay.</summary>
    /// <returns>A task that completes when the shadow is ready.</returns>
    internal async Task ClearValidatedReplay()
    {
        // The rebuilt collection of a promotion that was cut short after moving the primary aside is the only copy that
        // can be read. Put it in place, so the read model is there while this replay runs.
        if (await IsPromotionInterrupted())
        {
            await PublishInterruptedPromotion();
        }

        // A promotion that was cut short before the primary was moved aside leaves the claimed collection behind. It
        // belongs to a replay that is being superseded, and left there it would make this replay's own claim fail.
        await DropIfExists(PromotingCollectionName);

        // Clear what this replay owns: the replay shadow. Should the mode have been changed underneath this call, the
        // collection resolved would be the primary, and the guard refuses rather than wiping the live read model.
        await Clear(GetCollection(), isReplaying: true);

        // Clearing keeps the format the shadow was created with, and the promotion would carry it to the read model.
        await MatchShadowToRequestedFormat();

        // What was applied to the read model before is not in the rebuilt documents, so none of it may suppress an event of the replay.
        await new AppliedLedger(database).Clear(readModel.Identifier);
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
            // Also forgets the known formats, whether this sink promoted or another silo held the claim.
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

    TimeOfDayFormat? KnownFormatFor(ReplayRouting route) => route == ReplayRouting.Shadow ? _replayFormat : _primaryFormat;

    void RouteTo(ReplayRouting route)
    {
        _routing = route;
        ForgetFormat();
    }

    async ValueTask<TimeOfDayFormat> ResolveFormatOf(ReplayRouting route, bool createMissing)
    {
        int version;
        lock (_formatLock)
        {
            if (KnownFormatFor(route) is { } known) return known;
            version = _formatVersion;
        }

        var name = route == ReplayRouting.Shadow ? ReplayCollectionName : _names.Primary;
        var listed = await Listed(name);
        var created = listed is null && RequestedFormat == TimeOfDayFormat.Text;
        if (created && !createMissing) return TimeOfDayFormat.Text;

        // An empty container here would hide the rebuilt one that a promotion cut short left beside it (#7293).
        if (created && route == ReplayRouting.Primary && await FinishInterruptedPromotion())
        {
            return await ResolveFormatOf(route, createMissing);
        }

        if (created)
        {
            await TextTimeContainer.Create(database, name);
            listed = await Listed(name);

            // Gone again already. Not remembered, so the text write is refused instead of creating a container of dates.
            if (listed is null) return TimeOfDayFormat.Text;
        }

        var format = TextTimeContainer.FormatOf(listed);

        // A container of dates never costs listing its indexes.
        if (created || format == TimeOfDayFormat.Text)
        {
            var indexes = await (await database.GetCollection<BsonDocument>(name).Indexes.ListAsync()).ToListAsync();
            TextTimeContainer.ThrowIfIncomplete(name, format, indexes);
        }

        var warn = false;
        lock (_formatLock)
        {
            // Forgotten while looking it up: the answer may describe a container that is no longer there.
            if (version == _formatVersion)
            {
                if (route == ReplayRouting.Shadow) _replayFormat = format;
                else _primaryFormat = format;
            }

            if (listed is not null && format == TimeOfDayFormat.Date && RequestedFormat == TimeOfDayFormat.Text)
            {
                warn = _warnedOfDates.Add(name);
            }
        }

        if (warn) _logger.ContainerHoldsTimesOfDayAsDates(name, readModel.Identifier);
        return format;
    }

    async Task MatchShadowToRequestedFormat()
    {
        // Only called once the shadow has passed the guards of Clear, which also cover what may be dropped here.
        try
        {
            if (TextTimeContainer.FormatOf(await Listed(ReplayCollectionName)) == RequestedFormat) return;

            await DropIfExists(ReplayCollectionName);
            if (RequestedFormat == TimeOfDayFormat.Text)
            {
                await TextTimeContainer.Create(database, ReplayCollectionName);
            }
        }
        finally
        {
            ForgetFormat();
        }
    }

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
            await DropIfExists(ReplayCollectionName);
            await RepairPrimary(context);
            return;
        }

        Guard(SinkCollectionOperation.Rename, _names.Primary, () => SinkCollectionGuards.ThrowIfCannotMovePrimaryAside(_names, context.RevertContainerName));

        // A rename keeps the identity of a collection. Reading it before the claim makes it known even when another
        // server finishes this promotion right after the claim.
        var claimed = await CollectionUuid(ReplayCollectionName);
        if (!await TryClaimReplayCollection())
        {
            return;
        }

        // From the claim until the last rename the read model may be without a primary collection, and another server can
        // take this promotion for one that was cut short and finish it. The primary is then the claimed collection, and
        // must not be moved aside.
        if (!await IsStillToBePromoted(claimed))
        {
            return;
        }

        var primary = await CollectionUuid(_names.Primary);
        if (primary is not null)
        {
            if (primary.Equals(claimed))
            {
                return;
            }

            try
            {
                await Rename(_names.Primary, context.RevertContainerName);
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

        if (!await IsStillToBePromoted(claimed))
        {
            return;
        }

        try
        {
            await Rename(PromotingCollectionName, _names.Primary);
        }
        catch (MongoCommandException exception) when (IsNamespaceConflict(exception))
        {
            if (!await IsPrimary(claimed))
            {
                throw;
            }
        }
    }

    /// <summary>
    /// Checks whether the claimed collection is still waiting to be promoted.
    /// </summary>
    /// <param name="claimed">The identity of the claimed collection.</param>
    /// <returns>True when it is; false when another server already made it the primary.</returns>
    /// <exception cref="SinkCollectionOperationRefused">The claimed collection is neither waiting nor the primary.</exception>
    async Task<bool> IsStillToBePromoted(BsonValue? claimed)
    {
        // A rename moves the collection in one step, so when it is not found under the first name it is under the second.
        if (claimed?.Equals(await CollectionUuid(PromotingCollectionName)) == true) return true;
        if (await IsPrimary(claimed)) return false;

        await ThrowIfPromotingCollectionChanged(claimed);
        return true;
    }

    /// <summary>
    /// Makes sure the read model has a primary collection when the end of a replay is repeated and the replay collection
    /// is gone: the rebuilt collection if it is still there, otherwise the one this replay moved aside.
    /// </summary>
    /// <param name="context">The context of the replay, which knows the exact name of the collection it moved aside.</param>
    /// <returns>A task that completes when there is nothing left to repair.</returns>
    async Task RepairPrimary(Chronicle.Storage.ReadModels.ReplayContext context)
    {
        var revert = context.RevertContainerName.Value;
        var names = await ExistingAmong(_names.Primary, PromotingCollectionName, revert);
        if (names.Contains(_names.Primary)) return;

        if (names.Contains(PromotingCollectionName))
        {
            await PublishInterruptedPromotion();
            return;
        }

        if (names.Contains(revert) && await TryRenameToPrimary(revert))
        {
            _logger.PreviousCollectionPutBack(readModel.Identifier, _names.Primary, revert);
        }
    }

    async Task PublishInterruptedPromotion()
    {
        try
        {
            if (await TryRenameToPrimary(PromotingCollectionName))
            {
                _logger.InterruptedPromotionFinished(readModel.Identifier, _names.Primary);
            }
        }
        finally
        {
            // The format known so far is that of a missing container, and the rebuilt one may hold the other.
            ForgetFormat();
        }
    }

    /// <summary>
    /// Renames a collection to the primary. When another server got there first, the primary exists and that is enough.
    /// </summary>
    /// <param name="source">The collection to rename.</param>
    /// <returns>True when this call performed the rename.</returns>
    async Task<bool> TryRenameToPrimary(string source)
    {
        try
        {
            await Rename(source, _names.Primary);
            return true;
        }
        catch (MongoCommandException exception) when (IsNamespaceConflict(exception))
        {
            if (!await CollectionExists(_names.Primary))
            {
                throw;
            }

            return false;
        }
    }

    async Task<bool> IsPromotionInterrupted()
    {
        var names = await ExistingAmong(_names.Primary, PromotingCollectionName);
        return !names.Contains(_names.Primary) && names.Contains(PromotingCollectionName);
    }

    async Task<bool> IsPrimary(BsonValue? claimed) =>
        claimed?.Equals(await CollectionUuid(_names.Primary)) == true;

    async Task<IReadOnlyCollection<string>> ExistingAmong(params string[] names)
    {
        var filter = new BsonDocument("name", new BsonDocument("$in", new BsonArray(names)));
        using var cursor = await database.ListCollectionNamesAsync(new ListCollectionNamesOptions { Filter = filter });
        return await cursor.ToListAsync();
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
        await (writes ?? UnfencedSinkWrites.Instance).DeleteMany(collection, FilterDefinition<BsonDocument>.Empty);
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

    async Task<BsonDocument?> Listed(string name)
    {
        var options = new ListCollectionsOptions { Filter = new BsonDocument("name", name) };
        var collections = await (await database.ListCollectionsAsync(options)).ToListAsync();
        return collections.Count > 0 ? collections[0] : null;
    }

    async Task<BsonValue?> CollectionUuid(string name)
    {
        var listed = await Listed(name);
        return listed is not null && listed.TryGetValue("info", out var info) && info.AsBsonDocument.TryGetValue("uuid", out var uuid)
            ? uuid
            : null;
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
            await database.DropCollectionAsync(name);
        }
    }
}
