// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Serialization;

namespace Cratis.Chronicle.Projections.ModelBound.for_ModelBoundProjectionBuilder.when_building;

public class with_mismatched_composite_child_key_order : Specification
{
    [Theory]
    [InlineData(typeof(CatalogWithReversedRemoval))]
    [InlineData(typeof(CatalogWithReversedJoin))]
    void should_reject_composite_mappings_that_address_the_same_collection_in_a_different_order(Type modelType)
    {
        var eventTypes = new EventTypesForSpecifications([typeof(ItemAdded), typeof(ItemRemoved), typeof(ItemRenamed)]);
        var builder = new ModelBoundProjectionBuilder(new CamelCaseNamingPolicy(), eventTypes);

        Catch.Exception(() => builder.Build(modelType)).ShouldBeOfExactType<ConflictingCompositeKeyParts>();
    }

    [EventType]
    public record ItemAdded(string Owner, int Number);

    [EventType]
    public record ItemRemoved(string Owner, int Number);

    [EventType]
    public record ItemRenamed(string Owner, int Number, string Title);

    public record ItemKey(string Owner, int Number);

    public record Item([Key] ItemKey Id);

    public record JoinedItem(
        [Key] ItemKey Id,
        [Join<ItemRenamed>(CompositeKey = new[] { nameof(ItemRenamed.Number), nameof(ItemRenamed.Owner) })] string Title);

    public record CatalogWithReversedRemoval(
        [ChildrenFrom<ItemAdded>(CompositeKey = new[] { nameof(ItemAdded.Owner), nameof(ItemAdded.Number) })]
        [RemovedWith<ItemRemoved>(CompositeKey = new[] { nameof(ItemRemoved.Number), nameof(ItemRemoved.Owner) })]
        IEnumerable<Item> Items);

    public record CatalogWithReversedJoin(
        [ChildrenFrom<ItemAdded>(CompositeKey = new[] { nameof(ItemAdded.Owner), nameof(ItemAdded.Number) })]
        IEnumerable<JoinedItem> Items);
}
