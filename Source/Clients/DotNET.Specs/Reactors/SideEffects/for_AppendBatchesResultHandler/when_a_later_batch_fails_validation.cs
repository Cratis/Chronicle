// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reactors.SideEffects.for_AppendBatchesResultHandler;

public class when_a_later_batch_fails_validation : given.a_reactor_delivery_with_an_event_log
{
    const string ValidationError = "invalid test event";
    readonly EventSourceId _rejectedSource = EventSourceId.New();
    ReactorSideEffectFailure _failure;

    void Establish()
    {
        _eventLog.AppendMany(Arg.Is<IEnumerable<EventForEventSourceId>>(events => events.Single().EventSourceId == _rejectedSource))
            .Returns(AppendManyResult.Failed(CorrelationId.New(), [new AppendError(ValidationError)]));
    }

    async Task Because()
    {
        var result = await new AppendBatchesResultHandler().Handle(_reactorContext, _eventStore, AppendBatches.Of(
            [new object()],
            [new EventForEventSourceId(_rejectedSource, new object())]));
        result.TryGetError(out var failure);
        _failure = failure!;
    }

    [Fact] void should_report_the_rejected_batch_as_a_reactor_side_effect_failure()
    {
        var appendFailure = _failure.AppendFailures.Single();
        appendFailure.Errors.Single().ShouldEqual(ValidationError);
        appendFailure.TargetEventSourceIds.Single().ShouldEqual(_rejectedSource);
    }
}
