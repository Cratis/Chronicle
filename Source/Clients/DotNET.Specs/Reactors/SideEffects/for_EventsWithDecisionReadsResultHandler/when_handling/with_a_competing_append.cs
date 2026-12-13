// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.for_EventSequence.when_immediate_appends_are_refused.given;
using Cratis.Chronicle.ReadModels;
using Cratis.Monads;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Reactors.SideEffects.for_EventsWithDecisionReadsResultHandler.when_handling;

public class with_a_competing_append : a_unit_with_native_sequence
{
    Result<ReactorSideEffectFailure> _result;
    ReactorSideEffectFailure _failure;

    void Establish() =>
        _sequences.AppendManyForEventSources(Arg.Any<Contracts.Sequences.AppendManyForEventSourcesRequest>(), Arg.Any<CallContext>())
            .Returns(CommandResult<Contracts.Sequences.AppendManyResponse>.Success(Guid.NewGuid(), new()
            {
                SequenceNumbers = [],
                ConstraintViolations = [],
                ConcurrencyViolations = [new() { EventSourceId = "dependency", ExpectedSequenceNumber = 7, ActualSequenceNumber = 9 }],
                Errors = []
            }));

    async Task Because()
    {
        var eventStore = Substitute.For<IEventStore>();
        eventStore.EventLog.Returns(CreateLog());
        _result = await new EventsWithDecisionReadsResultHandler().Handle(
            new(Events.EventContext.Empty, new object(), ReactorContextValues.Empty),
            eventStore,
            new EventsWithDecisionReads(
                [new EventForEventSourceId("target", "changed")],
                [new DecisionRead<object>("dependency", null, "store", "tenant", 7, [new EventType("changed", EventTypeGeneration.First)])]));
        _result.TryGetError(out _failure);
    }

    [Fact] void should_fail_so_the_observer_redelivers() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_a_concurrency_violation() => _failure.AppendFailures.Single().HasConcurrencyViolation.ShouldBeTrue();
}
