// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers;

public class when_a_parent_predecessor_is_unusable_but_the_sink_can_place_the_child : given.a_parent_key_history
{
    Key _key;

    void Establish()
    {
        _parent.GetKeyResolverFor(_parentEventType).Returns(_ => (_, _, _) =>
            Task.FromResult<KeyResolverResult>(new UnusableTemporalKey("rootId", nameof(String), nameof(DateOnly))));
        _sink.FindOrDefault(Arg.Is<Key>(key => Equals(key.Value, ParentSource))).Returns(Task.FromResult<ExpandoObject?>(new ExpandoObject()));
    }

    async Task Because()
    {
        await Append(0, _parentEventType, ParentSource, new { rootId = "unusable" });
        await Append(1, _childEventType, ChildSource, new { parentId = ParentSource });
        _key = ((ResolvedKey)await _resolveChild(_storage, _sink, await _storage.GetEventAt(1))).Key;
    }

    [Fact] void should_place_the_child_under_the_existing_root() => _key.Value.ShouldEqual(ParentSource);
    [Fact] void should_place_the_child_at_its_own_identifier() => _key.ArrayIndexers.All.Single().Identifier.ShouldEqual(ChildSource);
}
