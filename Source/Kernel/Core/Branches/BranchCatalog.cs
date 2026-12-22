// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Branches;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchCatalog"/>.
/// </summary>
/// <param name="storage">The <see cref="IStorage"/> holding the catalog.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <param name="clock">Optional <see cref="TimeProvider"/>; defaults to <see cref="TimeProvider.System"/>.</param>
/// <remarks>
/// <para>
/// Every lifecycle transition is appended to the namespace's system event sequence before the catalog entry is saved:
/// a failed append leaves the catalog as it was, and a retry records the transition again.
/// </para>
/// <para>
/// While a branch has a lease or an ended entry is pending storage removal, a reminder sweeps the catalog every minute,
/// so a branch nobody looks at still warns, expires and is purged on time and failed removals are retried. Registering a rehearsal or starting a branch prepares its storage - the event store
/// database a rehearsal has of its own, or the suffixed tables a branch keeps in its origin's - and discarding or purging a
/// branch deletes what it stored: its suffixed collections and tables in its origin's event store database and its read models.
/// </para>
/// <para>
/// The deletion is handed to <see cref="IBranchStorageCleanup"/> without waiting for it. Deleting deactivates the branch's
/// grains, and an observer of the branch still catching up may be waiting for this catalog to answer
/// <see cref="GetForkPoints"/>; waiting for the deletion in this turn would wait for that observer while it waits for this turn.
/// </para>
/// <para>
/// The open entries are kept in memory, sorted by fork point per origin, for the origins asking which branches forked
/// before an event (<see cref="GetForkPoints"/>). The catalog is only written by this grain, so the copy stays current.
/// Starting a branch takes the fork point and records the branch in one turn, so an origin asking after an event was
/// appended either sees the branch or gets a branch whose fork point is at or after the event.
/// </para>
/// <para>
/// Merge fences are activation-local and expire after 30 minutes. Recording a merge renews the fence for a full
/// cleanup window. Cleanup that outlasts that window or the catalog activation is no longer protected from new writes.
/// </para>
/// </remarks>
public class BranchCatalog(IStorage storage, ILogger<BranchCatalog> logger, TimeProvider? clock = null) : Grain, IBranchCatalog, IRemindable
{
    /// <summary>
    /// The name of the reminder that sweeps the catalog.
    /// </summary>
    internal const string SweepReminderName = "chronicle-branches:sweep";

    /// <summary>
    /// How long a merge fence can be held before recording the merge or finishing cleanup.
    /// </summary>
    internal static readonly TimeSpan MergeFenceLifetime = TimeSpan.FromMinutes(30);

    static readonly TimeSpan _sweepPeriod = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _removalRetryGrace = 5 * _sweepPeriod;
    static readonly TimeSpan _maxRemovalRetryDelay = TimeSpan.FromHours(1);
    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    readonly Dictionary<(BranchName Name, BranchId Id, DateTimeOffset LastChanged), (TimeSpan Delay, DateTimeOffset NextAttemptAt)> _removalRetries = [];
    readonly Dictionary<Guid, string> _rehearsalObserverStarts = [];
    readonly Dictionary<EventStoreNamespaceName, (Guid Token, long RenewedAt)> _mergeFences = [];
    readonly Dictionary<EventStoreNamespaceName, HashSet<EventSequenceId>> _confirmedSequences = [];
    BranchCatalogKey _key = default!;
    IBranchCatalogStorage? _catalogStorage;
    Dictionary<(BranchName Name, BranchId Id), BranchDescriptor>? _open;
    int _mergedEvents;
    RehearsalName? _discardingRehearsal;

    IBranchCatalogStorage Catalog => _catalogStorage ??= storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).Branches;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _key = BranchCatalogKey.Parse(this.GetPrimaryKeyString());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor> RegisterRehearsal(RehearsalName rehearsal, bool allowMerge)
    {
        RehearsalName.EnsureValid(rehearsal);
        EnsureNotDiscarding();
        var suffix = BranchSuffix.For(rehearsal);
        if ((await Catalog.GetStorageRemovalPending()).Any(entry => entry.IsRehearsal && entry.Suffix == suffix))
        {
            throw new RehearsalInUse(rehearsal, "storage from its previous merge is still being removed");
        }

        var id = BranchId.ForRehearsal(rehearsal);
        var existing = await FindRehearsal(rehearsal);
        if (existing is not null && existing.AllowMerge == allowMerge)
        {
            return existing;
        }

        var now = _clock.GetUtcNow();
        var registered = existing is null
            ? BranchDescriptor.ForRehearsal(rehearsal, allowMerge, now)
            : existing with { AllowMerge = allowMerge, LastChanged = now };

        // Preparing first refuses a rehearsal whose event store database the storage cannot name, such as one past
        // MongoDB's database name limit, before anything about it is recorded.
        await PrepareStorage(registered);
        await Append(registered.Name, id, new RehearsalRegistered(rehearsal, allowMerge));
        await Save(registered);
        logger.RehearsalRegistered(rehearsal, allowMerge);
        return registered;
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor[]> PrepareDiscardRehearsal(RehearsalName rehearsal, bool dryRun)
    {
        RehearsalDiscardScope.RequireDryRun(dryRun);
        EnsureNotDiscarding();
        var scope = BranchScope.ForRehearsal(_key.Namespace, rehearsal);
        var catalog = storage.GetEventStoreWithoutProvisioning(_key.EventStore).GetNamespace(_key.Namespace).Branches;
        var entries = (await catalog.GetAllWithoutProvisioning()).ToArray();
        var entry = entries.FirstOrDefault(scope.Describes) ?? throw new BranchNotFoundForScope(scope);
        var others = entries.Where(other => !other.IsRehearsal || other.Id != entry.Id).ToArray();
        if (!dryRun && _rehearsalObserverStarts.ContainsValue(rehearsal.Physical))
        {
            throw new RehearsalInUse(rehearsal, "an observer is starting");
        }

        if (others.Any(other => !other.IsRehearsal && other.Status.IsOpen() && other.Origin.Rehearsal?.Physical == rehearsal.Physical))
        {
            throw new RehearsalInUse(rehearsal, "a branch is still open on it");
        }

        if (!dryRun)
        {
            _discardingRehearsal = rehearsal;
        }

        return others;
    }

    /// <inheritdoc/>
    public async Task<bool> TryAdmitRehearsalObserver(RehearsalName rehearsal, Guid admission)
    {
        if (_discardingRehearsal?.Physical == rehearsal.Physical || await FindRehearsal(rehearsal) is null)
        {
            return false;
        }

        _rehearsalObserverStarts.Add(admission, rehearsal.Physical);
        return true;
    }

    /// <inheritdoc/>
    public Task ReleaseRehearsalObserver(Guid admission)
    {
        _rehearsalObserverStarts.Remove(admission);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task DiscardRehearsal(RehearsalName rehearsal, bool storageRemoved)
    {
        RehearsalDiscardScope.RequireDryRun(dryRun: false);
        if (_discardingRehearsal?.Physical != rehearsal.Physical)
        {
            throw new InvalidOperationException("The rehearsal is not reserved for discard.");
        }

        try
        {
            if (storageRemoved)
            {
                var entry = await FindRehearsal(rehearsal) ?? throw new BranchNotFoundForScope(BranchScope.ForRehearsal(_key.Namespace, rehearsal));
                await Append(entry.Name, entry.Id, new RehearsalDiscarded(rehearsal));
                await Catalog.Delete(entry.Name, entry.Id);
                _open?.Remove((entry.Name, entry.Id));
                _confirmedSequences.Remove(BranchScope.ForRehearsal(_key.Namespace, rehearsal).ScopedNamespace);
            }
        }
        finally
        {
            _discardingRehearsal = null;
        }
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor> Start(BranchName name, BranchId id, BranchOrigin origin, IEnumerable<string> tags, BranchLease lease)
    {
        EnsureNotDiscarding();
        BranchName.EnsureValid(name);
        BranchId.EnsureValid(id);
        if (await Catalog.Get(name, id) is not null)
        {
            throw new BranchAlreadyExists(name, id);
        }

        if (!origin.IsMain)
        {
            BranchRules.EnsureCanStartFrom(origin, await Catalog.GetOpen(origin.Value));
        }

        var forkPoint = await ForkPointOf(origin);
        var mainForkPoint = origin.IsMain ? forkPoint : await ForkPointOf(BranchOrigin.Main);
        var branch = BranchDescriptor.ForBranch(name, id, origin, forkPoint, tags, lease, _clock.GetUtcNow(), mainForkPoint);

        await Append(name, id, new BranchStarted(
            branch.Name,
            branch.Id,
            branch.Origin,
            branch.ForkPoint,
            branch.Tags,
            branch.Lease!.Duration,
            branch.Lease.GracePeriod,
            branch.LeaseExpires!.Value));
        await Save(branch);
        await PrepareStorage(branch);
        await EnsureSweeping();
        logger.BranchStarted(name, id, origin, forkPoint);
        return branch;
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor?> Get(BranchName name, BranchId id)
    {
        var branch = await Catalog.Get(name, id);
        return branch is null ? null : await Record(BranchLifecycle.Advance(branch, _clock.GetUtcNow()));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<BranchDescriptor>> GetOpen(BranchName name)
    {
        var now = _clock.GetUtcNow();
        var open = new List<BranchDescriptor>();
        foreach (var branch in await Catalog.GetOpen(name))
        {
            var current = await Record(BranchLifecycle.Advance(branch, now));
            if (current.Status.IsOpen())
            {
                open.Add(current);
            }
        }

        return open;
    }

    /// <inheritdoc/>
    public Task<BranchDescriptor> EnsureWritable(BranchScope scope) => ConfirmWritable(scope, null);

    /// <inheritdoc/>
    public Task<BranchDescriptor> EnsureWritable(BranchScope scope, EventSequenceId sequenceId) => ConfirmWritable(scope, sequenceId);

    /// <inheritdoc/>
    public async Task<BranchDescriptor?> Find(BranchScope scope)
    {
        if (scope.Rehearsal is { } rehearsal)
        {
            EnsureNotDiscarding(rehearsal);
        }

        var branch = (await Catalog.GetOpen()).FirstOrDefault(scope.Describes);
        return branch is null ? null : await Record(BranchLifecycle.Advance(branch, _clock.GetUtcNow()));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<BranchForkPoint>> GetForkPoints(BranchOrigin origin)
    {
        _open ??= (await Catalog.GetOpen()).ToDictionary(branch => (branch.Name, branch.Id));
        return BranchForkPoint.For(_key.Namespace, _open.Values, origin).All;
    }

    /// <inheritdoc/>
    public Task<BranchMergeFence> BeginMerge(BranchScope scope)
    {
        var scopedNamespace = scope.ScopedNamespace;
        if (CurrentMergeFence(scopedNamespace) is not null)
        {
            throw new BranchIsMerging(scope);
        }

        var token = Guid.NewGuid();
        KeepMergeFence(scopedNamespace, token);
        return Task.FromResult(new BranchMergeFence(token, _confirmedSequences.TryGetValue(scopedNamespace, out var sequences) ? [.. sequences] : []));
    }

    /// <inheritdoc/>
    public Task ReleaseMerge(BranchScope scope, Guid fence)
    {
        var scopedNamespace = scope.ScopedNamespace;
        if (CurrentMergeFence(scopedNamespace) == fence)
        {
            RemoveMergeFence(scopedNamespace);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor> RecordMerge(BranchScope scope, int mergedEvents, Guid fence)
    {
        var scopedNamespace = scope.ScopedNamespace;
        if (CurrentMergeFence(scopedNamespace) != fence)
        {
            throw new BranchMergeFenceLost(scope);
        }

        var merged = await RecordMerge(scope, mergedEvents);
        KeepMergeFence(scopedNamespace, fence);
        return merged;
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor> RecordMerge(BranchScope scope, int mergedEvents)
    {
        if (scope.Rehearsal is { } rehearsal)
        {
            EnsureNotDiscarding(rehearsal);
        }

        var branch = (await Catalog.GetOpen()).FirstOrDefault(scope.Describes) ?? throw new BranchNotFoundForScope(scope);
        var transition = BranchLifecycle.Merge(branch, _clock.GetUtcNow());
        _mergedEvents = mergedEvents;
        var merged = await Record(transition);
        logger.BranchMerged(merged.Name, merged.Id, mergedEvents);
        return merged;
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor> Renew(BranchName name, BranchId id)
    {
        var current = await Current(name, id);
        var renewed = await Record(BranchLifecycle.Renew(current, _clock.GetUtcNow()));
        logger.BranchRenewed(name, id, renewed.LeaseExpires);
        return renewed;
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor> Discard(BranchName name, BranchId id)
    {
        var current = await Current(name, id);
        var discarded = await Record(BranchLifecycle.Discard(current, _clock.GetUtcNow()));
        logger.BranchDiscarded(name, id);
        return discarded;
    }

    /// <inheritdoc/>
    public async Task Sweep()
    {
        var now = _clock.GetUtcNow();
        var leased = 0;
        foreach (var branch in await Catalog.GetOpen())
        {
            if (branch.IsRehearsal)
            {
                continue;
            }

            var current = await Record(BranchLifecycle.Advance(branch, now));
            if (current.Status.IsOpen())
            {
                leased++;
            }
        }

        var pending = (await Catalog.GetStorageRemovalPending()).ToArray();
        await RetryStorageRemovals(pending, now);

        if (leased == 0 && pending.Length == 0 && await this.GetReminder(SweepReminderName) is { } reminder)
        {
            await this.UnregisterReminder(reminder);
        }
    }

    /// <inheritdoc/>
    public Task ReceiveReminder(string reminderName, TickStatus status) =>
        reminderName == SweepReminderName ? Sweep() : Task.CompletedTask;

    async Task RetryStorageRemovals(BranchDescriptor[] pending, DateTimeOffset now)
    {
        var pendingKeys = pending.Select(branch => (branch.Name, branch.Id, branch.LastChanged)).ToHashSet();
        foreach (var key in _removalRetries.Keys.Where(key => !pendingKeys.Contains(key)).ToArray())
        {
            _removalRetries.Remove(key);
        }

        foreach (var branch in pending)
        {
            var key = (branch.Name, branch.Id, branch.LastChanged);
            var (delay, nextAttemptAt) = _removalRetries.GetValueOrDefault(key, (_removalRetryGrace, branch.LastChanged + _removalRetryGrace));
            if (now < nextAttemptAt)
            {
                continue;
            }

            logger.RetryingStorageRemoval(branch.Name, branch.Id);
            await GrainFactory.GetGrain<IBranchStorageCleanup>(_key).StartRemoving(BranchScope.For(_key.Namespace, branch));
            var doubledDelay = delay * 2;
            _removalRetries[key] = (doubledDelay < _maxRemovalRetryDelay ? doubledDelay : _maxRemovalRetryDelay, now + delay);
        }
    }

    Guid? CurrentMergeFence(EventStoreNamespaceName scopedNamespace)
    {
        if (!_mergeFences.TryGetValue(scopedNamespace, out var current))
        {
            return null;
        }

        if (_clock.GetElapsedTime(current.RenewedAt) < MergeFenceLifetime)
        {
            return current.Token;
        }

        RemoveMergeFence(scopedNamespace);
        return null;
    }

    void KeepMergeFence(EventStoreNamespaceName scopedNamespace, Guid token)
    {
        var now = _clock.GetTimestamp();
        _mergeFences[scopedNamespace] = (token, now);
        DelayDeactivationForMergeFences(now);
    }

    void RemoveMergeFence(EventStoreNamespaceName scopedNamespace)
    {
        _mergeFences.Remove(scopedNamespace);
        DelayDeactivationForMergeFences(_clock.GetTimestamp());
    }

    void DelayDeactivationForMergeFences(long now)
    {
        var remaining = _mergeFences.Values.Select(fence => MergeFenceLifetime - _clock.GetElapsedTime(fence.RenewedAt, now)).DefaultIfEmpty().Max();
        DelayDeactivation(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
    }

    async Task<BranchDescriptor> ConfirmWritable(BranchScope scope, EventSequenceId? sequenceId)
    {
        var scopedNamespace = scope.ScopedNamespace;
        if (CurrentMergeFence(scopedNamespace) is not null)
        {
            throw new BranchIsMerging(scope);
        }

        var branch = await WritableBranch(scope);
        if (sequenceId is not null)
        {
            if (!_confirmedSequences.TryGetValue(scopedNamespace, out var sequences))
            {
                _confirmedSequences[scopedNamespace] = sequences = [];
            }

            sequences.Add(sequenceId);
        }

        return branch;
    }

    async Task<BranchDescriptor> WritableBranch(BranchScope scope)
    {
        if (scope.IsRehearsal)
        {
            EnsureNotDiscarding(scope.Rehearsal);

            return await FindRehearsal(scope.Rehearsal!) ?? await RegisterRehearsal(scope.Rehearsal!, allowMerge: false);
        }

        var branch = (await Catalog.GetOpen()).FirstOrDefault(scope.Describes) ?? throw new BranchNotFoundForScope(scope);
        return await Record(BranchLifecycle.RenewOnActivity(branch, _clock.GetUtcNow()));
    }

    object EventFor(BranchDescriptor branch, BranchStatus entered) => entered switch
    {
        BranchStatus.Merged => new BranchMerged(branch.Name, branch.Id, branch.Kind, _mergedEvents),
        BranchStatus.Active => new BranchRenewed(branch.Name, branch.Id, branch.LeaseExpires!.Value),
        BranchStatus.Expiring => new BranchExpiring(branch.Name, branch.Id, branch.LeaseExpires!.Value),
        BranchStatus.Expired => new BranchExpired(branch.Name, branch.Id, branch.GraceEnds!.Value),
        BranchStatus.Discarded => new BranchDiscarded(branch.Name, branch.Id),
        BranchStatus.Purged => new BranchPurged(branch.Name, branch.Id),
        _ => throw new ArgumentOutOfRangeException(nameof(entered), entered, "There is no lifecycle event for entering the status.")
    };

    /// <summary>
    /// Get a branch with every transition it reached on its own recorded, so a refused renewal or discard still
    /// leaves the record of what happened, and each event describes the lease as it was when the status was entered.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <returns>The up to date <see cref="BranchDescriptor"/>.</returns>
    /// <exception cref="BranchNotFound">There is no branch with the name and identifier.</exception>
    async Task<BranchDescriptor> Current(BranchName name, BranchId id)
    {
        var branch = await Catalog.Get(name, id) ?? throw new BranchNotFound(name, id);
        return await Record(BranchLifecycle.Advance(branch, _clock.GetUtcNow()));
    }

    async Task<BranchDescriptor> Record(BranchTransition transition)
    {
        if (!transition.HasChanges)
        {
            return transition.Branch;
        }

        foreach (var entered in transition.Entered)
        {
            await Append(transition.Branch.Name, transition.Branch.Id, EventFor(transition.Branch, entered));
        }

        var branch = transition.Branch;
        var startRemoving = transition.Entered.Any(status => status is BranchStatus.Discarded or BranchStatus.Purged);
        if (startRemoving || transition.Entered.Contains(BranchStatus.Merged))
        {
            branch = branch with { StorageRemovalPending = true };

            // A pending removal must be recoverable as soon as it is saved.
            await EnsureSweeping();
        }

        await Save(branch);
        logger.BranchStatusChanged(branch.Name, branch.Id, branch.Status);
        if (!branch.Status.IsOpen())
        {
            _confirmedSequences.Remove(BranchScope.For(_key.Namespace, branch).ScopedNamespace);
        }

        // The cleanup is only started here, never awaited: it deactivates the branch's grains, which may be waiting for this turn.
        if (startRemoving)
        {
            await GrainFactory.GetGrain<IBranchStorageCleanup>(_key).StartRemoving(BranchScope.For(_key.Namespace, branch));
        }

        return branch;
    }

    async Task Save(BranchDescriptor branch)
    {
        await Catalog.Save(branch);
        if (_open is null)
        {
            return;
        }

        if (branch.Status.IsOpen())
        {
            _open[(branch.Name, branch.Id)] = branch;
        }
        else
        {
            _open.Remove((branch.Name, branch.Id));
        }
    }

    Task PrepareStorage(BranchDescriptor branch) =>
        storage.GetEventStore(_key.EventStore).GetNamespace(BranchScope.For(_key.Namespace, branch).ScopedNamespace).PrepareBranchStorage();

    async Task Append(BranchName name, BranchId id, object @event)
    {
        var result = await GrainFactory.GetSystemEventSequence(_key.EventStore, _key.Namespace).Append(BranchHistoryEntryConverters.EventSourceFor(name, id), @event);
        if (!result.IsSuccess)
        {
            throw new BranchLifecycleEventCouldNotBeAppended(name, id, @event.GetType());
        }
    }

    async Task<Concepts.Events.EventSequenceNumber> ForkPointOf(BranchOrigin origin) =>
        await storage
            .GetEventStore(_key.EventStore)
            .GetNamespace(origin.IsMain ? _key.Namespace : BranchScope.ForRehearsal(_key.Namespace, origin.Rehearsal!).ScopedNamespace)
            .GetEventSequence(EventSequenceId.Log)
            .GetTailSequenceNumber();

    void EnsureNotDiscarding(RehearsalName? target = null)
    {
        if (_discardingRehearsal is { } rehearsal && (target is null || rehearsal.Physical == target.Physical))
        {
            throw new RehearsalInUse(rehearsal, "discard is already in progress");
        }
    }

    async Task<BranchDescriptor?> FindRehearsal(RehearsalName rehearsal)
    {
        var suffix = BranchSuffix.For(rehearsal);
        return (await Catalog.GetOpen()).FirstOrDefault(entry => entry.IsRehearsal && entry.Suffix == suffix);
    }

    async Task EnsureSweeping()
    {
        if (await this.GetReminder(SweepReminderName) is null)
        {
            await this.RegisterOrUpdateReminder(SweepReminderName, _sweepPeriod, _sweepPeriod);
        }
    }
}
