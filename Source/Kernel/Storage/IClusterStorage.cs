// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage;

/// <summary>
/// Defines the storage for the cluster level.
/// </summary>
public interface IClusterStorage : Generations.IGenerationFloorDiscovery
{
    /// <summary>
    /// Get all the <see cref="EventStoreName">event stores</see> available.
    /// </summary>
    /// <returns>Collection of <see cref="EventStoreName"/>.</returns>
    Task<IEnumerable<EventStoreName>> GetEventStores();

    /// <summary>Compares the physical databases opened by two event store names in one namespace, without provisioning either.</summary>
    /// <param name="first">The first event store name.</param>
    /// <param name="second">The second event store name.</param>
    /// <param name="namespace">The namespace in both event stores.</param>
    /// <returns>Whether the databases are the same, different, or cannot be identified with certainty.</returns>
    Task<NamespaceDatabaseComparison> CompareNamespaceDatabases(EventStoreName first, EventStoreName second, EventStoreNamespaceName @namespace) =>
        Task.FromResult(NamespaceDatabaseComparison.Unknown);

    /// <summary>Verifies exclusive ownership of the physical rehearsal database.</summary>
    /// <param name="eventStore">The rehearsal's event store.</param>
    /// <param name="namespace">The scoped rehearsal namespace.</param>
    /// <param name="databaseName">The provider-resolved database name.</param>
    /// <exception cref="NotSupportedException">The provider cannot do this.</exception>
    /// <returns>Awaitable task; fails if ownership cannot be verified.</returns>
    Task VerifyRehearsalDatabaseOwnership(EventStoreName eventStore, EventStoreNamespaceName @namespace, string? databaseName) =>
        throw new NotSupportedException("This provider cannot verify exclusive rehearsal database ownership.");

    /// <summary>
    /// Observes all the <see cref="EventStoreName">event stores</see> available.
    /// </summary>
    /// <returns>Collection of <see cref="EventStoreName"/>.</returns>
    ISubject<IEnumerable<EventStoreName>> ObserveEventStores();

    /// <summary>
    /// Get the <see cref="IEventStoreStorage"/> for a specific <see cref="EventStoreName"/>.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> to get.</param>
    /// <param name="sinksFactory">Factory delegate that can create <see cref="ISinks"/>.</param>
    /// <returns>The <see cref="IEventStoreStorage"/> instance.</returns>
    IEventStoreStorage CreateStorageForEventStore(EventStoreName eventStore, SinksFactory sinksFactory);

    /// <summary>
    /// Saves the specified <see cref="EventStoreName"/> to the cluster storage.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> to save.</param>
    /// <returns>Awaitable task.</returns>
    Task SaveEventStore(EventStoreName eventStore);
}
