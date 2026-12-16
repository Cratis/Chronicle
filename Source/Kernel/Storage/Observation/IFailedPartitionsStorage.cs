// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// Defines a storage system for working with <see cref="FailedPartition"/>.
/// </summary>
public interface IFailedPartitionsStorage
{
    /// <summary>
    /// Gets an <see cref="IObservable{T}"/> for all instances of <see cref="FailedPartition"/>.
    /// </summary>
    /// <param name="observerId">Optional <see cref="ObserverId"/> it is for.</param>
    /// <returns>An observable of a collection of <see cref="FailedPartition"/>.</returns>
    ISubject<IEnumerable<FailedPartition>> ObserveAllFor(ObserverId? observerId = default);

    /// <summary>
    /// Save all the failed partitions.
    /// </summary>
    /// <param name="observerId"><see cref="ObserverId"/> it is for.</param>
    /// <param name="failedPartitions"><see cref="FailedPartitions"/> to save.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// This will overwrite all existing failed partitions with the information in this.
    /// It will also remove any failed partitions marked as resolved.
    /// </remarks>
    Task Save(ObserverId observerId, FailedPartitions failedPartitions);

    /// <summary>
    /// Remove every failed partition record for a specific <see cref="ObserverId"/>.
    /// </summary>
    /// <param name="observerId">The <see cref="ObserverId"/> to remove the records for.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Unlike saving an empty <see cref="FailedPartitions"/>, which only clears the partitions it is told are
    /// resolved, this removes every record keyed to the observer. That is what removing an observer needs: nothing
    /// keyed to it may survive it.
    /// </remarks>
    Task RemoveAllFor(ObserverId observerId);

    /// <summary>
    /// Counts the unresolved failed partitions across all observers in this namespace.
    /// </summary>
    /// <returns>The number of unresolved failed partitions.</returns>
    Task<long> CountUnresolved();

    /// <summary>
    /// Reads a bounded page of failed partition summaries in the provider's ascending identifier order.
    /// </summary>
    /// <param name="observerId">Optional observer to restrict the page and total to.</param>
    /// <param name="after">Exclusive cursor; use the last identifier on the previous page, or null to start.</param>
    /// <param name="take">The maximum number of summaries to return; must be positive.</param>
    /// <returns>The page and the total matching the observer filter, regardless of the cursor.</returns>
    /// <remarks>
    /// This is a live traversal, not a snapshot. Updating a failure does not change its position. Inserts after
    /// the cursor can appear on later pages; inserts at or before it require a fresh traversal. Concurrent writes
    /// can change the total between pages, and the total and page can be read at different instants.
    /// </remarks>
    /// <exception cref="NotSupportedException">The provider has not implemented summary reads.</exception>
    Task<FailedPartitionSummaryPage> GetSummariesFor(ObserverId? observerId, FailedPartitionId? after, int take) =>
        throw new NotSupportedException("The provider does not support failed partition summary reads.");

    /// <summary>
    /// Reads one failed partition and its retained attempts by identifier within this namespace.
    /// </summary>
    /// <param name="id">The failed partition identifier.</param>
    /// <returns>The failed partition, or null if it was not found.</returns>
    /// <exception cref="NotSupportedException">The provider has not implemented row-scoped reads.</exception>
    Task<FailedPartition?> GetById(FailedPartitionId id) =>
        throw new NotSupportedException("The provider does not support row-scoped failed partition reads.");

    /// <summary>
    /// Get all the failed partitions for a specific <see cref="ObserverId"/>.
    /// </summary>
    /// <param name="observerId">Optional <see cref="ObserverId"/> to get for.</param>
    /// <returns><see cref="FailedPartitions"/> instance.</returns>
    Task<FailedPartitions> GetFor(ObserverId? observerId);

    /// <summary>
    /// Get all failed partitions for a set of <see cref="ObserverId"/>.
    /// </summary>
    /// <param name="observerIds">The <see cref="ObserverId"/> values to get for.</param>
    /// <returns><see cref="FailedPartitions"/> instance.</returns>
    Task<FailedPartitions> GetFor(IEnumerable<ObserverId> observerIds);
}
