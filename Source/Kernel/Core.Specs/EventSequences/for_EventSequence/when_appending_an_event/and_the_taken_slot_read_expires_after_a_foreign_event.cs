// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_the_taken_slot_read_expires_after_a_foreign_event : given.an_append_with_settlement
{
    void Establish()
    {
        _anotherWriterStoresTheSameContent = true;
        _eventSequenceStorage.Configure().ReadBackAppend(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var deadline = call.Arg<CancellationToken>();
            var cursor = Substitute.For<IEventCursor>();
            cursor.Current.Returns(_log.Events.ToArray());
            cursor.MoveNext().Returns(_ => Task.FromResult(true), _ =>
            {
                // Return an already-completed false so WaitAsync cannot turn the provider's false into an exception.
                deadline.WaitHandle.WaitOne(TimeSpan.FromSeconds(5));
                return Task.FromResult(false);
            });
            return cursor;
        });
    }

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_report_an_unknown_outcome() => _result.Errors.ShouldContainOnly(AppendError.AppendOutcomeUnknown);
    [Fact] void should_not_retry_the_append() => _log.Events.Count.ShouldEqual(1);
}
