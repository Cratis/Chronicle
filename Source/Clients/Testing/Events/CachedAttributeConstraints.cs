// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Events.Constraints;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Reuses immutable attribute definitions. A fluent builder can capture its activated instance in a callback and
/// is deliberately kept outside this cache.
/// </summary>
/// <param name="catalog">The shared artifact catalog.</param>
/// <param name="attributes">The store-local provider for attribute-based constraints.</param>
internal sealed class CachedAttributeConstraints(TestingArtifactCatalog catalog, ICanProvideConstraints attributes) : ICanProvideConstraints
{
    /// <inheritdoc/>
    public IImmutableList<IConstraintDefinition> Provide() => catalog.GetAttributeConstraints(() =>
        attributes.Provide().Select(Freeze).ToImmutableList());

    static IConstraintDefinition Freeze(IConstraintDefinition definition) => definition switch
    {
        UniqueConstraintDefinition unique => unique with
        {
            EventsWithProperties = unique.EventsWithProperties.Select(Freeze).ToImmutableArray(),
            RemovedWith = unique.RemovedWith.ToImmutableArray(),
            RemovalEventDefinitions = unique.RemovalEventDefinitions.Select(Freeze).ToImmutableArray(),
            EventSequences = unique.EventSequences.ToImmutableArray()
        },
        UniqueEventTypeConstraintDefinition uniqueType => uniqueType with
        {
            EventTypeIds = uniqueType.EventTypeIds.ToImmutableArray(),
            RemovedWith = uniqueType.RemovedWith.ToImmutableArray(),
            EventSequences = uniqueType.EventSequences.ToImmutableArray()
        },
        ClosesStreamConstraintDefinition closes => closes with
        {
            EventTypeIds = closes.EventTypeIds.ToImmutableArray(),
            ReopenedBy = closes.ReopenedBy.ToImmutableArray(),
            EventSequences = closes.EventSequences.ToImmutableArray()
        },
        _ => throw new NotSupportedException($"Cannot cache constraint definition '{definition.GetType()}'.")
    };

    static UniqueConstraintEventDefinition Freeze(UniqueConstraintEventDefinition item) =>
        item with { Properties = item.Properties.ToImmutableArray() };
}
