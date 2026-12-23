// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_reference_is_not_from_the_event_sequence_of_the_projection : given.a_reference_waiting_for_its_parent
{
    [Theory]
    [InlineData("the-previous-sequence")]
    [InlineData(null)]
    public async Task should_leave_it_pending_without_reading_the_event_at_the_same_sequence_number(string? eventSequenceId)
    {
        var pending = (await _grain.GetFutures()).Single();
        await _grain.ResolveFuture(pending.Id);
        await _grain.AddPinnedFuture(pending with { EventSequenceId = eventSequenceId is null ? null : new EventSequenceId(eventSequenceId) });
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);

        await HandleEventFor("parent-key");
        await HandleEventFor("parent-key");

        _eventReads.ShouldEqual(0);
        _applied.ShouldEqual(0);
        (await _grain.GetFutures()).Single().Id.ShouldEqual(pending.Id);
        _logger.ReceivedCalls().Count(call =>
            call.GetMethodInfo().Name == nameof(ILogger.Log) &&
            LogLevel.Warning.Equals(call.GetArguments()[0]) &&
            call.GetArguments()[2]!.ToString()!.Contains(nameof(ProjectionFutureFromAnotherEventSequence))).ShouldEqual(1);
    }
}
