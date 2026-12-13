// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.for_EventSequence.when_immediate_appends_are_refused.given;
using Cratis.Chronicle.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Reactors.SideEffects.for_EventsWithDecisionReadsResultHandler.when_handling;

public class with_a_detached_read_and_no_competing_append : a_unit_with_native_sequence
{
    Result<ReactorSideEffectFailure> _result;

    async Task Because()
    {
        var eventStore = Substitute.For<IEventStore>();
        eventStore.EventLog.Returns(CreateLog());
        ClearCalls();
        _result = await new EventsWithDecisionReadsResultHandler().Handle(
            new(Events.EventContext.Empty, new object(), ReactorContextValues.Empty),
            eventStore,
            new EventsWithDecisionReads(
                [new EventForEventSourceId("target", "changed")],
                [new DecisionRead<object>("dependency", null, "store", "tenant", 7, [new EventType("changed", EventTypeGeneration.First)])]));
    }

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_append_in_one_request() => _sequences.ReceivedCalls().Count().ShouldEqual(1);
    [Fact] void should_guard_the_append_with_the_read() => _request.ConcurrencyScopes.Single(scope => scope.EventSourceId == "dependency").Scope.SequenceNumber.ShouldEqual(7UL);
}
