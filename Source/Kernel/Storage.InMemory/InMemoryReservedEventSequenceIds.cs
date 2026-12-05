// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.InMemory;

/// <summary>
/// Represents the in-memory implementation of <see cref="IReservedEventSequenceIds"/>.
/// </summary>
/// <remarks>
/// The in-memory provider has no physical collection or table names, so no event sequence identifier is reserved, and an identifier only shares storage with a built-in sequence when it is that sequence (or an inbox, by prefix); keys compare ordinally.
/// </remarks>
public class InMemoryReservedEventSequenceIds : IReservedEventSequenceIds
{
    /// <inheritdoc/>
    public bool IsReserved(EventSequenceId eventSequenceId) => false;

    /// <inheritdoc/>
    /// <remarks>Names are compared ordinally here, so an identifier that is not exactly a built-in one can never share storage with it.</remarks>
    public Task<EventSequenceId?> WellKnownDestinationOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId) =>
        Task.FromResult<EventSequenceId?>(null);
}
