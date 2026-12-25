// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_repairing_after_a_content_change;

public class and_several_observers_fail : given.a_production_event_log_with_rehearsals_and_branches
{
    readonly Exception _first = new InvalidOperationException("The reducer could not be asked");
    readonly Exception _second = new InvalidOperationException("The reactor could not be asked");
    Exception _error;

    void Establish()
    {
        ObserverIn("reducer", null).ReplayPartition(Arg.Any<Key>()).Returns(Task.FromException(_first));
        ObserverIn("reactor", null).ReplayPartition(Arg.Any<Key>()).Returns(Task.FromException(_second));
    }

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.Redact(ChangedAt, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System));

    [Fact] void should_throw_every_failure() => ((AggregateException)_error).InnerExceptions.ShouldContainOnly([_first, _second]);
}
