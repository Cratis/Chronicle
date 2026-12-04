// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_identifying_read_model_key_for_nested_event_within_grandchild_projection.given;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers;

public class when_falling_back_to_the_sink_for_a_nested_parent : a_three_level_hierarchy
{
    const string ItemKey = "item-key";
    IProjection _itemProjection;
    AppendedEvent _itemEvent;
    PreviewSink _sink;
    Key _result;

    void Establish()
    {
        var features = PropertyPath.Root.AddArrayIndex("features");
        var slices = features.AddArrayIndex("slices");
        RootProjection.ChildrenPropertyPath.Returns(PropertyPath.Root);
        FeatureProjection.ChildrenPropertyPath.Returns(features);
        SliceProjection.ChildrenPropertyPath.Returns(slices);

        var itemAdded = new EventType("item-added", 1);
        var items = slices.AddArrayIndex("items");
        _itemProjection = Substitute.For<IProjection>();
        _itemProjection.Identifier.Returns((ProjectionId)"items");
        _itemProjection.Path.Returns((ProjectionPath)items.Path);
        _itemProjection.HasParent.Returns(true);
        _itemProjection.Parent.Returns(SliceProjection);
        _itemProjection.ChildrenPropertyPath.Returns(items);
        _itemProjection.IdentifiedByProperty.Returns((PropertyPath)"itemId");
        _itemProjection.OwnEventTypes.Returns([itemAdded]);
        _itemEvent = CreateEvent(3, itemAdded, RootKey, new { sliceId = SliceKey, itemId = ItemKey }.AsExpandoObject());

        Storage.GetHeadSequenceNumber(Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(EventSequenceNumber.Unavailable);
        _sink = new PreviewSink("id");
        var document = new
        {
            id = RootKey,
            features = new[] { new { featureId = FeatureKey, slices = new[] { new { sliceId = SliceKey } } } }
        }.AsExpandoObject();
        _sink.Set(RootKey, document, 2);
    }

    async Task Because()
    {
        var resolver = KeyResolvers.FromParentHierarchy(
            _itemProjection,
            KeyResolvers.FromEventValueProvider(EventValueProviders.EventContent("itemId")),
            KeyResolvers.FromEventValueProvider(EventValueProviders.EventContent("sliceId")),
            _itemProjection.IdentifiedByProperty);
        _result = ((ResolvedKey)await resolver(Storage, _sink, _itemEvent)).Key;
    }

    [Fact] void should_resolve_the_root_that_holds_the_slice() => _result.Value.ShouldEqual(RootKey);
}
