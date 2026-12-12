// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_cached_children_during_replay.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_cached_children_during_replay;

public class and_finding_all_roots_holding_the_child : two_cached_roots_with_different_composite_children
{
    IReadOnlyCollection<Key> _result;

    async Task Because() => _result = await _sink.FindKeysHoldingChild(new ChildRemovedFromAll("[children]", "childId", ChildKey(2), ArrayIndexers.NoIndexers));

    [Fact] void should_return_only_the_root_with_the_matching_child() => _result.Single().ShouldEqual(Root("second"));
}
