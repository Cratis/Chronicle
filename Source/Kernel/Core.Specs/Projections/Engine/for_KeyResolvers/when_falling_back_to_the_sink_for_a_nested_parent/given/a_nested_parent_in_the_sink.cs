// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_identifying_read_model_key_for_nested_event_within_grandchild_projection.given;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_nested_parent.given;

public class a_nested_parent_in_the_sink : a_three_level_hierarchy
{
    protected const string ItemKey = "item-key";
    protected static readonly PropertyPath Features = PropertyPath.Root.AddArrayIndex("features");
    protected static readonly PropertyPath Slices = Features.AddArrayIndex("slices");
    protected static readonly PropertyPath Items = Slices.AddArrayIndex("items");
    protected static readonly PropertyPath ItemIdentifier = "itemId";
    protected AppendedEvent ItemEvent;
    IProjection _itemProjection;

    void Establish()
    {
        RootProjection.ChildrenPropertyPath.Returns(PropertyPath.Root);
        FeatureProjection.ChildrenPropertyPath.Returns(Features);
        SliceProjection.ChildrenPropertyPath.Returns(Slices);

        var itemAdded = new EventType("item-added", 1);
        _itemProjection = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _itemProjection.Identifier.Returns((ProjectionId)"items");
        _itemProjection.Path.Returns((ProjectionPath)Items.Path);
        _itemProjection.HasParent.Returns(true);
        _itemProjection.Parent.Returns(SliceProjection);
        _itemProjection.ChildrenPropertyPath.Returns(Items);
        _itemProjection.IdentifiedByProperty.Returns(ItemIdentifier);
        _itemProjection.OwnEventTypes.Returns([itemAdded]);
        ItemEvent = CreateEvent(3, itemAdded, RootKey, new { sliceId = SliceKey, itemId = ItemKey }.AsExpandoObject());

        Storage.GetHeadSequenceNumber(Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(EventSequenceNumber.Unavailable);
    }

    protected Task<KeyResolverResult> ResolveFrom(ExpandoObject document)
    {
        var sink = new PreviewSink("id");
        sink.Set(RootKey, document, 2);
        var resolver = KeyResolvers.FromParentHierarchy(
            _itemProjection,
            KeyResolvers.FromEventValueProvider(EventValueProviders.EventContent("itemId")),
            KeyResolvers.FromEventValueProvider(EventValueProviders.EventContent("sliceId")),
            ItemIdentifier);
        return resolver(Storage, sink, ItemEvent);
    }
}
