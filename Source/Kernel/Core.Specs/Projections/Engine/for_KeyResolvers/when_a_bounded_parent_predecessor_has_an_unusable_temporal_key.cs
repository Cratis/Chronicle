// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers;

public class when_a_bounded_parent_predecessor_has_an_unusable_temporal_key : given.a_parent_key_history
{
    Key _key;

    void Establish() => _parent.GetKeyResolverFor(_parentEventType).Returns(
        _ => (_, _, @event) => @event.Context.SequenceNumber.Value == 1
            ? Task.FromResult<KeyResolverResult>(new UnusableTemporalKey("rootId", nameof(String), nameof(DateOnly)))
            : _resolvers.FromEventValueProvider(EventValueProviders.EventContent("rootId"))(_storage, _sink, @event));

    async Task Because()
    {
        await Append(0, _parentEventType, ParentSource, new { rootId = OriginalRoot });
        await Append(1, _parentEventType, ParentSource, new { rootId = "unusable" });
        await Append(2, _childEventType, ChildSource, new { parentId = ParentSource });
        _key = ((ResolvedKey)await _resolveChild(_storage, _sink, await _storage.GetEventAt(2))).Key;
    }

    [Fact] void should_use_the_older_parent_event_with_a_usable_key() => _key.Value.ShouldEqual(OriginalRoot);
}
