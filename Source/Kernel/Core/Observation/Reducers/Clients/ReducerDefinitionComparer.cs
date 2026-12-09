// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.Reducers.Clients;

/// <summary>
/// Represents an implementation of <see cref="IReducerDefinitionComparer"/>.
/// </summary>
public class ReducerDefinitionComparer : IReducerDefinitionComparer
{
    /// <inheritdoc/>
    public ReducerDefinitionCompareResult Compare(ReducerDefinition? stored, ReducerDefinition incoming)
    {
        if (stored is null)
        {
            return ReducerDefinitionCompareResult.New;
        }

        var storedEventTypes = (stored.EventTypes ?? []).OrderBy(_ => _.EventType.Id).ToArray();
        var incomingEventTypes = incoming.EventTypes.OrderBy(_ => _.EventType.Id).ToArray();
        var definitionsAreEqual =
            ReducerDefinitionEvolution.HasSameConfiguration(stored, incoming) &&
            storedEventTypes.SequenceEqual(incomingEventTypes);

        return definitionsAreEqual
            ? ReducerDefinitionCompareResult.Same
            : ReducerDefinitionCompareResult.Different;
    }
}
