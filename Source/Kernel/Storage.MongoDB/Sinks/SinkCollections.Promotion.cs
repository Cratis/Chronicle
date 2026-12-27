// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <content>
/// Puts the result of a replay in place of the read model, and the read model back when that fails.
/// MongoDB has no command that exchanges two collections, so a promotion is three renames: the replay is claimed, the read
/// model is moved aside and the claimed collection takes its place. Each is atomic, and a collection keeps its UUID through
/// all of them, which is how a silo sees what another one has done.
/// </content>
public partial class SinkCollections
{
    const int MaxPromotionAttempts = 3;

    /// <summary>
    /// A rename waits for a lock on the database, so another silo can need more than a moment. Stays well below the time the replay job gives a promotion.
    /// </summary>
    static readonly TimeSpan _promotionPatience = TimeSpan.FromSeconds(2);
    static readonly TimeSpan _promotionPollInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>The read model this silo moved aside and has not put back.</summary>
    volatile MovedReadModel? _unrestored;

    /// <summary>The collection this silo claimed and has neither put in place nor handed back.</summary>
    volatile BsonValue? _claimed;

    /// <summary>The revert name, unique to a replay, of the replay whose rebuilt collection went away before it was in place.</summary>
    volatile string? _lostReplay;

    enum ReadModelPlacement
    {
        InPlace = 0,

        /// <summary>The replayed read model is in place.</summary>
        Promoted = 1,

        /// <summary>A writer created another collection under the name of the read model, and the earlier one is still aside.</summary>
        Displaced = 2,

        Missing = 3
    }

    enum ClaimedPlacement
    {
        NotInPlace = 0,
        PutInPlace = 1,

        /// <summary>Another silo did the rename.</summary>
        AlreadyInPlace = 2
    }

    /// <summary>
    /// Makes sure the read model is there before a replay is left, putting back what an unfinished promotion moved aside.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="SinkCollectionOperationRefused">The read model is missing, is not the one from before the replay, or can still be replaced.</exception>
    internal async Task EnsureReadModelIsInPlace()
    {
        await ThrowIfReadModelStaysAside();

        if (_claimed is { } own)
        {
            await HandReplayBack(own);
        }

        // Also when the read model is in place: a claimed collection means a promotion that can still move the read model
        // aside, and with it everything the released observer has written by then.
        if (await CollectionUuid(PromotingCollectionName) is { } claimed && await OwnsReplayNames() && await StaysClaimed(claimed))
        {
            ThrowReadModelNotInPlace();
        }
    }

    /// <summary>
    /// Forgets which events were applied when the replay that recorded them was not promoted; its documents are not the live ones.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal async Task ForgetPositionsOfUnpromotedReplay()
    {
        // Promoting renames the replay collection away, so one that is still there was not promoted.
        if (await CollectionExists(ReplayCollectionName) && await OwnsReplayNames())
        {
            await new AppliedLedger(database).Clear(readModel.Identifier);
        }
    }

    static bool IsPromoted(BsonValue? primary, BsonValue? claimed) => claimed?.Equals(primary) == true;

    async Task PromoteReplayCollection(Chronicle.Storage.ReadModels.ReplayContext context)
    {
        // The end of a replay is attempted more than once, and by then the read model from before it is back and nothing looks wrong.
        if (_lostReplay == context.RevertContainerName.Value)
        {
            await FailLostReplay(context.RevertContainerName.Value);
        }

        for (var attempt = 0; attempt < MaxPromotionAttempts; attempt++)
        {
            // A rename keeps the identity of a collection. Reading it before the claim makes it known even when another silo
            // finishes this promotion right after the claim.
            var replay = await Describe(ReplayCollectionName);
            if (replay.Exists)
            {
                // A collection that another silo claims in between looks empty here, so an empty replay is claimed as well, and only then believed.
                var hasDocuments = await CollectionHasDocuments(ReplayCollectionName);
                if (hasDocuments)
                {
                    Guard(SinkCollectionOperation.Rename, _names.Primary, () => SinkCollectionGuards.ThrowIfCannotMovePrimaryAside(_names, context.RevertContainerName));
                }

                if (await TryClaimReplayCollection(replaceLeftover: hasDocuments))
                {
                    _claimed = replay.Id;
                    await PromoteClaimed(context, _claimed);
                    return;
                }
            }

            var claimed = await CollectionUuid(PromotingCollectionName);
            if (claimed is not null && claimed.Equals(_claimed))
            {
                // Claimed by this silo when the replay was ended before. A silo ends one replay of an observer at a time, so nobody is promoting it now.
                await PromoteClaimed(context, claimed);
                return;
            }

            // Another silo claimed the replay. Returning means that the rebuilt read model is live: the caller then drops the
            // replay context and moves the observer past the replayed events. So the outcome has to be known first.
            if (claimed is not null && await StaysClaimed(claimed) && !await TryFinishFor(claimed))
            {
                Guard(SinkCollectionOperation.Rename, PromotingCollectionName, () => throw new SinkCollectionOperationRefused(
                    SinkCollectionOperation.Rename,
                    PromotingCollectionName,
                    "another silo claimed the replay and has not finished putting it in place"));
            }

            if (await ReplayIsGone())
            {
                if (await RebuiltCollectionIsLost(context.RevertContainerName.Value))
                {
                    await FailLostReplay(context.RevertContainerName.Value);
                }

                // Promoted by the other silo, or nothing was replayed. What this silo moved aside before is not the read model to go back to any more.
                _unrestored = null;
                _claimed = null;
                return;
            }

            // The other silo failed and handed the replay back, so it is promoted here.
        }

        Guard(SinkCollectionOperation.Rename, ReplayCollectionName, () => throw new SinkCollectionOperationRefused(
            SinkCollectionOperation.Rename,
            ReplayCollectionName,
            "other silos kept claiming the replay without finishing it"));
    }

    /// <summary>
    /// Whether the rebuilt collection went away without becoming the read model, for a replay that is neither waiting nor claimed any more.
    /// </summary>
    /// <param name="revert">The exact name of the collection this replay moved aside.</param>
    /// <returns>True when the replay has to be done again.</returns>
    async Task<bool> RebuiltCollectionIsLost(string revert)
    {
        if (_claimed is { } own && !await IsPromoted(own))
        {
            return true;
        }

        return await IsOnlyPreviousLeft(revert);
    }

    async Task<bool> IsOnlyPreviousLeft(string revert)
    {
        var names = await ExistingAmong(_names.Primary, revert);
        return !names.Contains(_names.Primary) && names.Contains(revert);
    }

    /// <summary>
    /// Fails the end of a replay whose rebuilt collection is gone, after putting back what the replay moved aside. The read model
    /// from before the replay lacks what happened since, so the observer must not continue after the replayed events.
    /// </summary>
    /// <param name="revert">The exact name of the collection this replay moved aside.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="SinkCollectionOperationRefused">Always, once the earlier read model is back.</exception>
    async Task FailLostReplay(string revert)
    {
        _lostReplay = revert;
        await PutPreviousBackWhenNothingIsLive(revert);
        throw new SinkCollectionOperationRefused(
            SinkCollectionOperation.Replay,
            _names.Primary,
            "the rebuilt collection is gone, so the replay has no result to put in place; start a new replay");
    }

    /// <summary>
    /// Puts back what this replay moved aside when the rebuilt collection is gone and nothing is live.
    /// </summary>
    /// <param name="revert">The exact name of the collection this replay moved aside.</param>
    /// <returns>Awaitable task.</returns>
    async Task PutPreviousBackWhenNothingIsLive(string revert)
    {
        if (!await IsOnlyPreviousLeft(revert)) return;

        try
        {
            await Rename(revert, _names.Primary);
            _logger.PreviousCollectionPutBack(readModel.Identifier, _names.Primary, revert);
        }
        catch (MongoCommandException exception) when (IsNamespaceConflict(exception))
        {
            // Another silo or a writer got there first, and a read model that is there is enough.
            if (!await CollectionExists(_names.Primary))
            {
                throw;
            }
        }
    }

    /// <summary>
    /// Promotes the claimed collection, or drops it when the replay wrote nothing.
    /// </summary>
    /// <remarks>
    /// A replay can write nothing because the event index had not caught up when its steps were prepared. Putting an empty
    /// collection in place would then wipe the read model, so the read model is left as it is.
    /// </remarks>
    /// <param name="context">The context for the replay.</param>
    /// <param name="claimed">The UUID of the claimed collection.</param>
    /// <returns>Awaitable task.</returns>
    async Task PromoteClaimed(Chronicle.Storage.ReadModels.ReplayContext context, BsonValue? claimed)
    {
        if (await CollectionHasDocuments(PromotingCollectionName))
        {
            await SwapIntoPlace(context, claimed);
            return;
        }

        // Without documents, or not there any more because another silo finished it.
        if (!await IsPromoted(claimed))
        {
            await ThrowIfPromotingCollectionChanged(claimed);
            await DropIfExists(PromotingCollectionName);
        }

        _claimed = null;
        await ThrowIfReadModelStaysAside();

        // Resuming a replay creates an empty replay collection, which hides that the rebuilt one is gone. A replay that wrote nothing moves nothing aside.
        if (await IsOnlyPreviousLeft(context.RevertContainerName.Value))
        {
            await FailLostReplay(context.RevertContainerName.Value);
        }
    }

    /// <summary>
    /// Finishes or undoes what an earlier replay left unfinished, so that the new one starts with a complete read model in place.
    /// </summary>
    /// <remarks>
    /// Never throws, because a new replay is also the way out when neither can be done. The claimed collection then stays: it
    /// is what tells every silo that there is no read model to go back to, and the claim of the new replay replaces it.
    /// </remarks>
    /// <returns>Awaitable task.</returns>
    async Task RecoverUnfinishedPromotion()
    {
        try
        {
            if (await CollectionUuid(PromotingCollectionName) is { } claimed)
            {
                await TryFinishFor(claimed);
            }
        }
        catch (Exception exception)
        {
            _logger.CouldNotFinishEarlierPromotion(PromotingCollectionName, _names.Primary, readModel.Identifier, exception);
        }

        if (_unrestored is { } moved)
        {
            await PutReadModelBack(moved);
        }
    }

    async Task SwapIntoPlace(Chronicle.Storage.ReadModels.ReplayContext context, BsonValue? claimed)
    {
        Guard(SinkCollectionOperation.Rename, _names.Primary, () => SinkCollectionGuards.ThrowIfCannotMovePrimaryAside(_names, context.RevertContainerName));
        var revert = context.RevertContainerName.Value;

        // What an earlier attempt moved aside is still the read model to go back to, not what a writer has created since.
        var moved = _unrestored is { } earlier ? earlier with { Claimed = claimed } : new MovedReadModel(revert, Original: null, claimed);

        try
        {
            if (_unrestored is null)
            {
                moved = moved with { Original = await CollectionUuid(_names.Primary) };
            }

            await MoveIntoPlace(revert, claimed);
        }
        catch
        {
            var placement = await PutReadModelBack(moved);
            if (placement == ReadModelPlacement.Missing)
            {
                // The claimed collection stays, which every silo recognizes as a promotion that is not finished.
                throw;
            }

            if (placement != ReadModelPlacement.Promoted)
            {
                // The failure that got us here is the one rethrown.
                await HandReplayBack(claimed);
                throw;
            }
        }

        _unrestored = null;
        _claimed = null;
    }

    async Task MoveIntoPlace(string revert, BsonValue? claimed)
    {
        // A writer can create the read model between the two renames, which then refuses the second.
        for (var attempt = 0; attempt < MaxPromotionAttempts; attempt++)
        {
            var primary = await Describe(_names.Primary);
            if (IsPromoted(primary.Id, claimed))
            {
                return;
            }

            if (primary.Exists && !await TryMovePrimaryAside(revert))
            {
                break;
            }

            if (await MoveClaimedIntoPlace(claimed) != ClaimedPlacement.NotInPlace)
            {
                return;
            }
        }

        Guard(SinkCollectionOperation.Rename, revert, () => throw new SinkCollectionOperationRefused(
            SinkCollectionOperation.Rename,
            revert,
            $"the revert collection '{revert}' already exists; start a new replay"));
    }

    /// <summary>
    /// Does the one rename that is left when another silo stopped after moving the read model aside.
    /// </summary>
    /// <remarks>
    /// It never moves a read model aside for another silo. Every silo has its own revert name, so a second silo doing that
    /// would not be refused and could move away what the first had just promoted. The last rename is safe to do for a silo
    /// that is still running: it takes the claimed collection with it, so the one that comes second has no source and fails.
    /// </remarks>
    /// <param name="claimed">The UUID of the claimed collection.</param>
    /// <returns>True when the claimed collection is the read model now.</returns>
    async Task<bool> TryFinishFor(BsonValue claimed)
    {
        if (await CollectionExists(_names.Primary) || !await CollectionHasDocuments(PromotingCollectionName))
        {
            return false;
        }

        var placement = await MoveClaimedIntoPlace(claimed);
        if (placement == ClaimedPlacement.PutInPlace)
        {
            _logger.InterruptedPromotionFinished(readModel.Identifier, _names.Primary);
        }

        return placement != ClaimedPlacement.NotInPlace;
    }

    async Task<bool> TryMovePrimaryAside(string revert)
    {
        try
        {
            await Rename(_names.Primary, revert);
        }
        catch (MongoCommandException exception) when (IsNamespaceConflict(exception))
        {
            // Not found means that there is nothing to move aside any more; existing means the revert name is taken.
            return exception.Code == NamespaceNotFound;
        }

        return true;
    }

    async Task<ClaimedPlacement> MoveClaimedIntoPlace(BsonValue? claimed)
    {
        // Another silo that finishes the same promotion takes the claimed collection with it. Nothing is refused then.
        var current = await CollectionUuid(PromotingCollectionName);
        if (claimed?.Equals(current) != true && await IsPromoted(claimed))
        {
            return ClaimedPlacement.AlreadyInPlace;
        }

        try
        {
            Guard(SinkCollectionOperation.Rename, PromotingCollectionName, () => SinkCollectionGuards.ThrowIfPromotingCollectionChanged(_names, claimed, current));
            await Rename(PromotingCollectionName, _names.Primary);
            return ClaimedPlacement.PutInPlace;
        }
        catch (MongoCommandException exception) when (exception.Code == NamespaceExists)
        {
            return await IsPromoted(claimed) ? ClaimedPlacement.AlreadyInPlace : ClaimedPlacement.NotInPlace;
        }
        catch (Exception exception) when (exception is SinkCollectionOperationRefused or MongoCommandException { Code: NamespaceNotFound })
        {
            if (!await IsPromoted(claimed))
            {
                throw;
            }

            return ClaimedPlacement.AlreadyInPlace;
        }
    }

    /// <summary>
    /// Puts the read model from before the replay back, unless something else is in its place. Never throws, so that the
    /// failure that stopped the promotion is the one reported.
    /// </summary>
    /// <param name="moved">The <see cref="MovedReadModel"/>.</param>
    /// <returns>Where that leaves the read model.</returns>
    async Task<ReadModelPlacement> PutReadModelBack(MovedReadModel moved)
    {
        try
        {
            var placement = await PlacementOf(moved);
            if (placement == ReadModelPlacement.Missing)
            {
                await Rename(moved.Revert, _names.Primary);
                placement = ReadModelPlacement.InPlace;
            }

            _unrestored = placement == ReadModelPlacement.Displaced ? moved : null;
            return placement;
        }
        catch (Exception exception)
        {
            _logger.CouldNotPutReadModelBack(moved.Revert, _names.Primary, readModel.Identifier, exception);
            _unrestored = moved;
            return ReadModelPlacement.Missing;
        }
    }

    async Task<ReadModelPlacement> PlacementOf(MovedReadModel moved)
    {
        var primary = await Describe(_names.Primary);
        if (IsPromoted(primary.Id, moved.Claimed))
        {
            return ReadModelPlacement.Promoted;
        }

        if (moved.Original is not null && moved.Original.Equals(primary.Id))
        {
            return ReadModelPlacement.InPlace;
        }

        if (!primary.Exists)
        {
            return ReadModelPlacement.Missing;
        }

        // The revert name is unique to this replay, so without it nothing was moved aside, or it has been put back.
        return await CollectionExists(moved.Revert) ? ReadModelPlacement.Displaced : ReadModelPlacement.InPlace;
    }

    /// <summary>
    /// Hands the replay back so that a later end of the replay can still promote it - but only when the promoting collection
    /// is still the one this silo claimed, never another replay's. A refused hand-back is logged by the guard.
    /// </summary>
    /// <param name="claimed">The UUID of the claimed collection.</param>
    /// <returns>Awaitable task.</returns>
    async Task HandReplayBack(BsonValue? claimed)
    {
        try
        {
            await ThrowIfPromotingCollectionChanged(claimed);
            await Rename(PromotingCollectionName, ReplayCollectionName);
            _claimed = null;
        }
        catch (SinkCollectionOperationRefused)
        {
        }
    }

    async Task<bool> StaysClaimed(BsonValue claimed)
    {
        var started = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(started) < _promotionPatience)
        {
            await Task.Delay(_promotionPollInterval);
            if (!claimed.Equals(await CollectionUuid(PromotingCollectionName)))
            {
                return false;
            }
        }

        return true;
    }

    async Task<bool> IsPromoted(BsonValue? claimed) => IsPromoted(await CollectionUuid(_names.Primary), claimed);

    async Task<bool> OwnsReplayNames()
    {
        try
        {
            await EnsureReplayNamesAreOwned();
            return true;
        }
        catch (SinkCollectionOperationRefused)
        {
            // The collections belong to another read model, so they say nothing about a replay of this one.
            return false;
        }
    }

    async Task ThrowIfPromotingCollectionChanged(BsonValue? claimed)
    {
        var current = await CollectionUuid(PromotingCollectionName);
        Guard(SinkCollectionOperation.Rename, PromotingCollectionName, () => SinkCollectionGuards.ThrowIfPromotingCollectionChanged(_names, claimed, current));
    }

    async Task ThrowIfReadModelStaysAside()
    {
        if (_unrestored is { } moved && await PutReadModelBack(moved) is ReadModelPlacement.Displaced or ReadModelPlacement.Missing)
        {
            ThrowReadModelNotInPlace();
        }
    }

    void ThrowReadModelNotInPlace() =>
        Guard(SinkCollectionOperation.Replay, _names.Primary, () => throw new SinkCollectionOperationRefused(
            SinkCollectionOperation.Replay,
            _names.Primary,
            "the read model is not in place, or a silo is still putting the replayed one there; start a new replay"));

    /// <summary>
    /// Represents a read model that a promotion moves aside.
    /// </summary>
    /// <param name="Revert">The name it is moved to.</param>
    /// <param name="Original">The UUID it had before the promotion, or null when there was no read model.</param>
    /// <param name="Claimed">The UUID of the collection that takes its place.</param>
    sealed record MovedReadModel(string Revert, BsonValue? Original, BsonValue? Claimed);
}
