// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Serialization;

namespace Cratis.Chronicle.Projections.ModelBound.for_ModelBoundProjectionBuilder.when_building;

public class with_composite_child_mappings : Specification
{
    readonly INamingPolicy _namingPolicy = new CamelCaseNamingPolicy();
    readonly IEventTypes _eventTypes = new EventTypesForSpecifications([typeof(ItemAdded), typeof(ItemRenamed), typeof(ItemRefreshed), typeof(ItemRemoved)]);
    ChildrenDefinition _modelBound;
    ChildrenDefinition _fluent;

    void Because()
    {
        var builder = new ModelBoundProjectionBuilder(_namingPolicy, _eventTypes);
        _modelBound = builder.Build(typeof(Catalog)).Children["items"];
        _fluent = BuildFluentChildren();
    }

    [Fact]
    void should_generate_the_same_join_as_the_fluent_builder()
    {
        var mapping = _modelBound.Join.Single();
        var fluentMapping = _fluent.Join.Single();
        mapping.Key.IsEqual(fluentMapping.Key).ShouldBeTrue();
        mapping.Value.On.ShouldEqual(fluentMapping.Value.On);
        mapping.Value.Key.ShouldEqual(fluentMapping.Value.Key);
        mapping.Value.Properties.ShouldEqual(fluentMapping.Value.Properties);
    }

    [Fact]
    void should_generate_the_same_key_and_parent_key_for_from_event_as_the_fluent_builder()
    {
        var eventType = _eventTypes.GetEventTypeFor(typeof(ItemRefreshed)).ToContract();
        var mapping = _modelBound.From.Single(pair => pair.Key.IsEqual(eventType)).Value;
        var fluentMapping = _fluent.From.Single(pair => pair.Key.IsEqual(eventType)).Value;
        mapping.Key.ShouldEqual(fluentMapping.Key);
        mapping.ParentKey.ShouldEqual(fluentMapping.ParentKey);
    }

    [Fact]
    void should_generate_the_same_removal_join_as_the_fluent_builder()
    {
        var mapping = _modelBound.RemovedWithJoin.Single();
        var fluentMapping = _fluent.RemovedWithJoin.Single();
        mapping.Key.IsEqual(fluentMapping.Key).ShouldBeTrue();
        mapping.Value.Key.ShouldEqual(fluentMapping.Value.Key);
    }

    ChildrenDefinition BuildFluentChildren()
    {
        var fluent = new ProjectionBuilderFor<Catalog>("catalog", typeof(Catalog), _namingPolicy, _eventTypes, new());
        fluent.Children(model => model.Items, children => children
            .IdentifiedBy(item => item.Id)
            .Join<ItemRenamed>(join => join
                .UsingCompositeKey<ItemKey>(key => key
                    .Set(part => part.Owner).To(@event => @event.Owner)
                    .Set(part => part.Number).To(@event => @event.Number))
                .Set(item => item.Title).To(@event => @event.Title)
                .Set(item => item.Description).To(@event => @event.Description))
            .From<ItemRefreshed>(from => from
                .UsingCompositeKey<ItemKey>(key => key
                    .Set(part => part.Owner).To(@event => @event.Owner)
                    .Set(part => part.Number).To(@event => @event.Number))
                .UsingParentKey(@event => @event.CatalogId))
            .RemovedWithJoin<ItemRemoved>(remove => remove
                .UsingCompositeKey<ItemKey>(key => key
                    .Set(part => part.Owner).To(@event => @event.Owner)
                    .Set(part => part.Number).To(@event => @event.Number))));
        return fluent.Build().Children["items"];
    }

    [EventType]
    public record ItemAdded(string Owner, int Number, Guid CatalogId);

    [EventType]
    public record ItemRenamed(string Owner, int Number, string Title, string Description);

    [EventType]
    public record ItemRefreshed(string Owner, int Number, Guid CatalogId);

    [EventType]
    public record ItemRemoved(string Owner, int Number);

    public record ItemKey(string Owner, int Number);

    [FromEvent<ItemRefreshed>(parentKey: nameof(ItemRefreshed.CatalogId), CompositeKey = new[] { nameof(ItemRefreshed.Owner), nameof(ItemRefreshed.Number) })]
    public record Item(
        [Key] ItemKey Id,
        [Join<ItemRenamed>(CompositeKey = new[] { nameof(ItemRenamed.Owner), nameof(ItemRenamed.Number) })] string Title,
        [Join<ItemRenamed>] string Description);

    public record Catalog(
        Guid Id,
        [ChildrenFrom<ItemAdded>(CompositeKey = new[] { nameof(ItemAdded.Owner), nameof(ItemAdded.Number) })]
        [RemovedWithJoin<ItemRemoved>(CompositeKey = new[] { nameof(ItemRemoved.Owner), nameof(ItemRemoved.Number) })]
        IEnumerable<Item> Items);
}
