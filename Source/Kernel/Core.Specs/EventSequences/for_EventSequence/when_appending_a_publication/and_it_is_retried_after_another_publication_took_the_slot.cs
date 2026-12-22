// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_a_publication;

public class and_it_is_retried_after_another_publication_took_the_slot : given.a_publication_with_an_unknown_append_outcome
{
    static readonly EventSequenceNumber _next = EventSequenceNumber.First.Next();

    AppendResult _repeated;

    async Task Establish()
    {
        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call => _log.GetRange(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1), cancellationToken: call.ArgAt<CancellationToken>(5)));
        _storedInSlot = _other;
        await Publish();
        _storedInSlot = _own;
    }

    async Task Because()
    {
        _result = await Publish();
        _repeated = await Publish();
    }

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_store_it_after_the_other_publication() => _result.SequenceNumber.ShouldEqual(_next);
    [Fact] void should_answer_a_repeat_with_the_same_slot() => _repeated.SequenceNumber.ShouldEqual(_next);
    [Fact] async Task should_store_it_exactly_once() => (await _log.GetTailSequenceNumber()).ShouldEqual(_next);
    [Fact] async Task should_keep_the_other_publication() => (await _log.TryGetPublications([_other.Id]))[_other.Id].SequenceNumber.ShouldEqual(EventSequenceNumber.First);
}
