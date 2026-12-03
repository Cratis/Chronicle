// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_the_parent_of_a_direct_child_is_the_root;

/// <summary>
/// Characterizes today's behavior for #6413.
/// </summary>
public class with_parent_history_and_with_a_matching_child_under_another_root : given.a_root_in_the_sink
{
    KeyResolverResult _result;

    void Establish()
    {
        AddRoot(OtherRootKey, ParentKey);
        AddParentHistory();
    }

    async Task Because() => _result = await Resolve(ParentKey);

    [Fact] void should_place_the_child_under_the_root_from_parent_history() => _result.ShouldEqual(new ResolvedKey(ChildPlacement(ParentKey)));
    [Fact] void should_only_probe_for_the_existing_child_in_the_root() => SinkQueries.ShouldEqual([ExistingChildQuery]);

    [Fact]
    async Task should_read_parent_history_from_the_root_stream() => await Storage.Received(1).GetInstancesOfAnyInRange(
        Arg.Is<IEnumerable<EventSourceId>>(sources => sources.SequenceEqual(new EventSourceId[] { ParentKey })),
        Arg.Any<IEnumerable<EventTypeId>>(),
        Arg.Any<EventSequenceNumber>(),
        Arg.Any<EventSequenceNumber>(),
        Arg.Any<CancellationToken>());
}
