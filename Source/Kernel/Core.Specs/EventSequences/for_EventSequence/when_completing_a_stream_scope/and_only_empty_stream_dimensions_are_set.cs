// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_completing_a_stream_scope;

public class and_only_empty_stream_dimensions_are_set : given.an_event_sequence_with_closed_streams
{
    Result<EventSequenceNumber, CompleteStreamError> _result;

    async Task Because() => _result = await _eventSequence.CompleteStream(new ClosedStreamScope(EventStreamType: string.Empty, EventStreamId: string.Empty));

    [Fact] void should_report_empty_scope() => _result.GetError().ShouldEqual(CompleteStreamError.EmptyScope);
    [Fact] async Task should_not_close_any_scope() => (await _closures.GetAll()).ShouldBeEmpty();
}
