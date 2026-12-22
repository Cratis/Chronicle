// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class and_the_name_lookup_temporarily_fails : given.an_event_sequence_in_a_branch
{
    Exception _firstError;
    long _writesBeforeRetry;
    EventSequenceNumber _firstAppend;
    bool _savedBeforeAdmission;
    AppendResult _retryResult;

    protected override EventSequenceId SequenceId => "orders";

    void Establish()
    {
        _reservedEventSequenceIds.WellKnownDestinationOf(EventStore, Namespace, SequenceId)
            .Returns(Task.FromException<EventSequenceId?>(new InvalidOperationException()), Task.FromResult<EventSequenceId?>(null));
        _catalog.EnsureWritable(_scope, SequenceId).Returns(_ =>
        {
            _savedBeforeAdmission = StateWrites > 0;
            return _branch;
        });
    }

    async Task Because()
    {
        _firstError = await Catch.Exception(() => AppendAnEvent());
        _firstAppend = _appendedSequenceNumber;
        _writesBeforeRetry = StateWrites;
        _retryResult = await AppendAnEvent();
    }

    [Fact] void should_refuse_the_first_append() => _firstError.ShouldBeOfExactType<ReservedEventSequenceName>();
    [Fact] void should_not_write_an_event_on_refusal() => _firstAppend.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_not_register_on_refusal() => _writesBeforeRetry.ShouldEqual(0);
    [Fact] void should_save_before_admitting_the_retry() => _savedBeforeAdmission.ShouldBeTrue();
    [Fact] void should_allow_the_retry() => _retryResult.IsSuccess.ShouldBeTrue();
}
