// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Events;
using Grpc.Core;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranches"/> that talks to the kernel.
/// </summary>
/// <param name="eventStore">The <see cref="IEventStore"/> the branches belong to.</param>
public class Branches(IEventStore eventStore) : IBranches
{
    /// <summary>
    /// The origin name of main.
    /// </summary>
    internal const string MainOrigin = "Main";

    readonly IChronicleServicesAccessor _servicesAccessor = (eventStore.Connection as IChronicleServicesAccessor)!;

    /// <inheritdoc/>
    public async Task RegisterRehearsal(RehearsalName rehearsal, bool allowMerge = false, CancellationToken cancellationToken = default)
    {
        RehearsalName.EnsureValid(rehearsal);
        var services = await _servicesAccessor.GetServices(cancellationToken);
        await services.Branches.RegisterRehearsal(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Rehearsal = rehearsal.Value,
                AllowMerge = allowMerge
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
    }

    /// <inheritdoc/>
    public async Task<RehearsalDiscardResult> DiscardRehearsal(RehearsalName rehearsal, bool dryRun = false, CancellationToken cancellationToken = default)
    {
        RehearsalName.EnsureValid(rehearsal);
        if (!dryRun)
        {
            throw new NotSupportedException("Destructive rehearsal discard is not yet available (Chronicle#6826). Use dryRun: true to preview the targets.");
        }

        var services = await _servicesAccessor.GetServices(cancellationToken);
        var result = await services.Branches.DiscardRehearsal(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Rehearsal = rehearsal.Value,
                DryRun = dryRun
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
        return new(result.ScopedNamespace, result.EventStoreDatabase, result.ReadModelContainers);
    }

    /// <inheritdoc/>
    public Task<IBranch> Start(BranchName name, BranchId id, BranchLease lease, IEnumerable<string>? tags = default, CancellationToken cancellationToken = default) =>
        Start(name, id, MainOrigin, lease, tags, cancellationToken);

    /// <inheritdoc/>
    public Task<IBranch> Start(BranchName name, BranchId id, RehearsalName rehearsal, BranchLease lease, IEnumerable<string>? tags = default, CancellationToken cancellationToken = default) =>
        Start(name, id, RehearsalName.EnsureValid(rehearsal).Value, lease, tags, cancellationToken);

    /// <inheritdoc/>
    public async Task<IBranch?> Get(BranchName name, BranchId id, CancellationToken cancellationToken = default)
    {
        var services = await _servicesAccessor.GetServices(cancellationToken);
        var branch = await services.Branches.GetBranch(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Name = name.Value,
                Id = id.Value
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
        return branch is null ? null : new Branch(this, branch);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<IBranch>> GetOpen(BranchName name, CancellationToken cancellationToken = default)
    {
        var services = await _servicesAccessor.GetServices(cancellationToken);
        var branches = await services.Branches.GetOpenBranches(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Name = name.Value
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
        return branches
            .Where(branch => branch.Kind == Contracts.Branches.BranchKind.Branch)
            .Select(branch => (IBranch)new Branch(this, branch))
            .ToArray();
    }

    /// <inheritdoc/>
    public Task<IEventStore> ForRehearsal(RehearsalName rehearsal, CancellationToken cancellationToken = default) =>
        Open(BranchNamespaces.ForRehearsal(eventStore.Namespace, rehearsal), branch: null);

    /// <inheritdoc/>
    public async Task MergeRehearsal(RehearsalName rehearsal, IEnumerable<EventSequenceNumber>? events = default, CancellationToken cancellationToken = default)
    {
        RehearsalName.EnsureValid(rehearsal);
        var services = await _servicesAccessor.GetServices(cancellationToken);
        await services.Branches.MergeRehearsal(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Rehearsal = rehearsal.Value,
                SequenceNumbers = [.. (events ?? []).Select(_ => _.Value)]
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
    }

    /// <summary>
    /// Renew the lease of a branch.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The renewed branch.</returns>
    internal async Task<IBranch> Renew(BranchName name, BranchId id, CancellationToken cancellationToken)
    {
        var services = await _servicesAccessor.GetServices(cancellationToken);
        await services.Branches.RenewBranch(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Name = name.Value,
                Id = id.Value
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
        return await GetRequired(name, id, cancellationToken);
    }

    /// <summary>
    /// Discard a branch.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The discarded branch.</returns>
    internal async Task<IBranch> Discard(BranchName name, BranchId id, CancellationToken cancellationToken)
    {
        var services = await _servicesAccessor.GetServices(cancellationToken);
        await services.Branches.DiscardBranch(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Name = name.Value,
                Id = id.Value
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
        return await GetRequired(name, id, cancellationToken);
    }

    /// <summary>
    /// Merge a branch into its origin.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <param name="events">The sequence numbers of the events in the branch's event log to merge; empty merges every event.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>A handle describing the merged branch.</returns>
    internal async Task<IBranch> Merge(BranchName name, BranchId id, IEnumerable<EventSequenceNumber>? events, CancellationToken cancellationToken)
    {
        var services = await _servicesAccessor.GetServices(cancellationToken);
        await services.Branches.MergeBranch(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Name = name.Value,
                Id = id.Value,
                SequenceNumbers = [.. (events ?? []).Select(_ => _.Value)]
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
        return await GetRequired(name, id, cancellationToken);
    }

    /// <summary>
    /// Open the event store as seen from within a rehearsal or branch.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the rehearsal or branch is addressed as.</param>
    /// <param name="branch">The <see cref="BranchName"/> of a branch, or null for a rehearsal.</param>
    /// <returns>The <see cref="IEventStore"/> of the rehearsal or branch.</returns>
    /// <exception cref="BranchesNotSupported">The event store was not created by a Chronicle client.</exception>
    internal Task<IEventStore> Open(EventStoreNamespaceName @namespace, BranchName? branch) =>
        eventStore is EventStore { ScopeOpener: { } open }
            ? open(@namespace, branch)
            : throw new BranchesNotSupported(eventStore.GetType());

    static CallContext CallContextFor(CancellationToken cancellationToken) => new(new CallOptions(cancellationToken: cancellationToken));

    async Task<IBranch> Start(BranchName name, BranchId id, string origin, BranchLease lease, IEnumerable<string>? tags, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lease);
        lease.EnsureValid();
        var services = await _servicesAccessor.GetServices(cancellationToken);
        await services.Branches.StartBranch(
            new()
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Name = name.Value,
                Id = id.Value,
                Origin = origin,
                Tags = [.. tags ?? []],
                LeaseDuration = lease.Duration,
                GracePeriod = lease.GracePeriod
            },
            CallContextFor(cancellationToken)).EnsureSuccess();
        return await GetRequired(name, id, cancellationToken);
    }

    async Task<IBranch> GetRequired(BranchName name, BranchId id, CancellationToken cancellationToken) =>
        await Get(name, id, cancellationToken) ?? throw new BranchNotFound(name, id);
}
