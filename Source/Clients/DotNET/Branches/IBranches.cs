// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Defines the rehearsals and branches of the namespace an event store is connected to.
/// </summary>
public interface IBranches
{
    /// <summary>
    /// Register a rehearsal the application declared, with its merge setting.
    /// </summary>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <param name="allowMerge">Whether the rehearsal may be merged into main; off unless the application opts in.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidRehearsalName">The name is not a valid rehearsal name.</exception>
    Task RegisterRehearsal(RehearsalName rehearsal, bool allowMerge = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Preview a rehearsal's discard targets. Destructive discard is not yet available (Chronicle#6826).
    /// </summary>
    /// <param name="rehearsal">The rehearsal to preview.</param>
    /// <param name="dryRun">Pass true to preview the targets. False is refused by the server.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>The rehearsal's discard targets.</returns>
    /// <exception cref="NotSupportedException">The implementation does not support discarding rehearsals.</exception>
    Task<RehearsalDiscardResult> DiscardRehearsal(RehearsalName rehearsal, bool dryRun = false, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    /// <summary>
    /// Start a branch of main.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>: what kind of work the branch holds.</param>
    /// <param name="id">The <see cref="BranchId"/> to get the branch back by later.</param>
    /// <param name="lease">The required <see cref="BranchLease"/>; there is no default.</param>
    /// <param name="tags">Optional tags.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>The started <see cref="IBranch"/>.</returns>
    /// <exception cref="ArgumentNullException">There is no lease.</exception>
    /// <exception cref="InvalidBranchLease">The lease is not usable.</exception>
    Task<IBranch> Start(BranchName name, BranchId id, BranchLease lease, IEnumerable<string>? tags = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Start a branch of a rehearsal.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>: what kind of work the branch holds.</param>
    /// <param name="id">The <see cref="BranchId"/> to get the branch back by later.</param>
    /// <param name="rehearsal">The <see cref="RehearsalName"/> to start the branch from.</param>
    /// <param name="lease">The required <see cref="BranchLease"/>; there is no default.</param>
    /// <param name="tags">Optional tags.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>The started <see cref="IBranch"/>.</returns>
    /// <exception cref="ArgumentNullException">There is no lease.</exception>
    /// <exception cref="InvalidBranchLease">The lease is not usable.</exception>
    /// <exception cref="InvalidRehearsalName">The rehearsal name is not valid.</exception>
    Task<IBranch> Start(BranchName name, BranchId id, RehearsalName rehearsal, BranchLease lease, IEnumerable<string>? tags = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get a branch by its name and identifier.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="IBranch"/>, or <see langword="null"/> if there is none.</returns>
    Task<IBranch?> Get(BranchName name, BranchId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the open branches with a name.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>The branches with the name that are active, expiring or expired.</returns>
    Task<IEnumerable<IBranch>> GetOpen(BranchName name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the event store as seen from within a rehearsal: appends go to the rehearsal and read models read the rehearsal
    /// over production. The first append registers the rehearsal when the application has not registered it.
    /// </summary>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="IEventStore"/> of the rehearsal.</returns>
    Task<IEventStore> ForRehearsal(RehearsalName rehearsal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Merge a rehearsal into production, which deletes the rehearsal. Only a rehearsal registered to allow merging can be
    /// merged; its next use starts it again, fresh and empty.
    /// </summary>
    /// <remarks>
    /// Merging appends the rehearsal's events to production with a reference to the event each came from and never changes
    /// what production already has. It is rejected as a whole when production changed an event source after the rehearsal
    /// last saw it, or when an event being merged was appended with an effect receipt, since receipts are not merged.
    /// Events left out of a selection are deleted when the merge succeeds.
    /// </remarks>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <param name="events">The sequence numbers of the events in the rehearsal's event log to merge; omit to merge every event of every event sequence.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task MergeRehearsal(RehearsalName rehearsal, IEnumerable<EventSequenceNumber>? events = default, CancellationToken cancellationToken = default);
}
