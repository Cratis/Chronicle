// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Defines a handle to a branch: a copy of main or a rehearsal, started at runtime, held by a lease.
/// </summary>
/// <remarks>
/// A handle describes the branch as it was when the handle was obtained; <see cref="Renew"/> and <see cref="Discard"/>
/// return a handle describing it afterwards.
/// </remarks>
public interface IBranch
{
    /// <summary>
    /// Gets the <see cref="BranchName"/>.
    /// </summary>
    BranchName Name { get; }

    /// <summary>
    /// Gets the <see cref="BranchId"/> the application supplied.
    /// </summary>
    BranchId Id { get; }

    /// <summary>
    /// Gets what the branch was started from: <c language="text">Main</c> or the name of a rehearsal.
    /// </summary>
    string Origin { get; }

    /// <summary>
    /// Gets the sequence number of the origin's event log tail when the branch was started.
    /// </summary>
    EventSequenceNumber ForkPoint { get; }

    /// <summary>
    /// Gets the tags the branch was given.
    /// </summary>
    IEnumerable<string> Tags { get; }

    /// <summary>
    /// Gets the <see cref="BranchLease"/>.
    /// </summary>
    BranchLease Lease { get; }

    /// <summary>
    /// Gets the <see cref="BranchStatus"/>.
    /// </summary>
    BranchStatus Status { get; }

    /// <summary>
    /// Gets when the branch was started.
    /// </summary>
    DateTimeOffset Started { get; }

    /// <summary>
    /// Gets when the lease runs out.
    /// </summary>
    DateTimeOffset LeaseExpires { get; }

    /// <summary>
    /// Gets the namespace the branch is addressed as.
    /// </summary>
    EventStoreNamespaceName Namespace { get; }

    /// <summary>
    /// Renew the lease, which also makes an expired branch writable again.
    /// </summary>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>A handle describing the renewed branch.</returns>
    Task<IBranch> Renew(CancellationToken cancellationToken = default);

    /// <summary>
    /// Discard the branch on purpose.
    /// </summary>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>A handle describing the discarded branch.</returns>
    Task<IBranch> Discard(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the event store as seen from within the branch: its event log and other event sequences append to the branch,
    /// and its read models read the branch's own read models over those of its origin.
    /// </summary>
    /// <remarks>
    /// Only reactors marked with <see cref="RunsInBranchAttribute"/> for the name of the branch run in it.
    /// </remarks>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="IEventStore"/> of the branch.</returns>
    Task<IEventStore> GetEventStore(CancellationToken cancellationToken = default);
}
