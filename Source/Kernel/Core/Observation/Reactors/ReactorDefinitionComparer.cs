// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reactors;

namespace Cratis.Chronicle.Observation.Reactors;

/// <summary>
/// Represents an implementation of <see cref="IReactorDefinitionComparer"/>.
/// </summary>
public class ReactorDefinitionComparer : IReactorDefinitionComparer
{
    /// <inheritdoc/>
    public ReactorDefinitionCompareResult Compare(ReactorDefinition? stored, ReactorDefinition incoming)
    {
        if (stored is null)
        {
            return ReactorDefinitionCompareResult.New;
        }

        var storedEventTypes = (stored.EventTypes ?? []).Select(_ => _.EventType.Id).Order().ToArray();
        var incomingEventTypes = incoming.EventTypes.Select(_ => _.EventType.Id).Order().ToArray();
        return storedEventTypes.SequenceEqual(incomingEventTypes)
            ? ReactorDefinitionCompareResult.Same
            : ReactorDefinitionCompareResult.Different;
    }
}
