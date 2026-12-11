// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Branches;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranch"/>.
/// </summary>
/// <param name="branches">The <see cref="Branches"/> the branch belongs to.</param>
/// <param name="information">The <see cref="BranchInformationResponse"/> the kernel described the branch with.</param>
internal sealed class Branch(Branches branches, BranchInformationResponse information) : IBranch
{
    /// <inheritdoc/>
    public BranchName Name { get; } = information.Name;

    /// <inheritdoc/>
    public BranchId Id { get; } = information.Id;

    /// <inheritdoc/>
    public string Origin { get; } = information.Origin;

    /// <inheritdoc/>
    public EventSequenceNumber ForkPoint { get; } = information.ForkPoint;

    /// <inheritdoc/>
    public IEnumerable<string> Tags { get; } = [.. information.Tags ?? []];

    /// <inheritdoc/>
    public BranchLease Lease { get; } = new(information.LeaseDuration, information.GracePeriod);

    /// <inheritdoc/>
    public BranchStatus Status { get; } = (BranchStatus)(int)information.Status;

    /// <inheritdoc/>
    public DateTimeOffset Started { get; } = information.Started;

    /// <inheritdoc/>
    public DateTimeOffset LeaseExpires { get; } = information.LeaseExpires;

    /// <inheritdoc/>
    public EventStoreNamespaceName Namespace { get; } = information.Namespace;

    /// <inheritdoc/>
    public Task<IBranch> Renew(CancellationToken cancellationToken = default) => branches.Renew(Name, Id, cancellationToken);

    /// <inheritdoc/>
    public Task<IBranch> Discard(CancellationToken cancellationToken = default) => branches.Discard(Name, Id, cancellationToken);

    /// <inheritdoc/>
    public Task<IBranch> Merge(IEnumerable<EventSequenceNumber>? events = default, CancellationToken cancellationToken = default) =>
        branches.Merge(Name, Id, events, cancellationToken);

    /// <inheritdoc/>
    public Task<IEventStore> GetEventStore(CancellationToken cancellationToken = default) => branches.Open(Namespace, Name);
}
