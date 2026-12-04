// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Checks client-directed writes against the event store's registered event type ownership.
/// </summary>
internal static class SystemSequenceAppendRules
{
    /// <summary>
    /// The message returned when a client-directed write is refused.
    /// </summary>
    public const string Refusal = "Clients may not append server-owned event types to the system event sequence.";

    /// <summary>
    /// Checks a destination and the registered owner of one event type.
    /// </summary>
    /// <param name="sequence">The destination.</param>
    /// <param name="owner">The registered owner.</param>
    /// <returns>Whether the write must be refused.</returns>
    public static bool Refuses(EventSequenceId sequence, EventTypeOwner owner) => sequence == EventSequenceId.System && owner == EventTypeOwner.Server;

    /// <summary>
    /// Reads ownership by identifier, which applies to every generation of the type.
    /// </summary>
    /// <param name="storage">The target event store's event type registry.</param>
    /// <param name="ids">The event type identifiers to check.</param>
    /// <returns>The server-owned identifiers among those requested.</returns>
    public static async Task<HashSet<EventTypeId>> ServerOwnedTypes(IEventTypesStorage storage, IEnumerable<EventTypeId> ids)
    {
        var distinct = ids.Distinct().ToArray();
        if (distinct.Length == 0)
        {
            return [];
        }

        var schemas = await storage.GetFor(distinct);
        return schemas.Where(_ => _.Owner == EventTypeOwner.Server).Select(_ => _.Type.Id).ToHashSet();
    }
}
