// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_reusing_fold_parent_history;

public class and_another_event_resolves_the_same_request : Specification
{
    readonly IEventSequenceStorage _storage = Substitute.For<IEventSequenceStorage>();
    AppendedEvent _found;

    async Task Because()
    {
        var previousEvent = new FoldParentHistorySink(_storage);
        await FoldParentHistorySink.ReadCandidate(_storage, previousEvent, "parent", ["a"], 5, 5);
        _storage.WithParentHistory("parent", AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new("a", 1), 5));
        var nextEvent = new FoldParentHistorySink(_storage);
        _found = (await FoldParentHistorySink.ReadCandidate(_storage, nextEvent, "parent", ["a"], 5, 5))!;
    }

    [Fact] void should_find_the_parent_that_the_previous_event_did_not_see() => _found.Context.SequenceNumber.Value.ShouldEqual(5UL);
}
