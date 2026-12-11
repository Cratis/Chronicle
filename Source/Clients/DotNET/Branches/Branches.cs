// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Queries;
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
