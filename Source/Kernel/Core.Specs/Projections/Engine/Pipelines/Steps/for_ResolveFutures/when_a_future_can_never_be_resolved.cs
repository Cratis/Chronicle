// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

/// <summary>
/// The futures here are new and the event cannot create a parent, so neither their age nor a failed retry is the cause.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_future_can_never_be_resolved : given.futures_that_can_be_parked
{
    [Fact]
    public async Task should_report_a_child_path_the_projection_no_longer_has()
    {
        var future = AddWaiting(1, TimeSpan.Zero, "removed-children");

        await Handle(_unrelatedEventType);

        _reported.ShouldEqual([(future.Id, ParkReason.ChildPathNotFound)]);
    }

    [Theory]
    [InlineData("the-previous-sequence")]
    [InlineData(null)]
    public async Task should_report_a_reference_that_is_not_from_the_event_sequence_of_the_projection(string? eventSequenceId)
    {
        var future = AddWaitingReference(1, eventSequenceId is null ? null : new EventSequenceId(eventSequenceId));

        await Handle(_unrelatedEventType);

        _reported.ShouldEqual([(future.Id, ParkReason.EventSequenceChanged)]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_report_a_copy_of_an_event_the_event_sequence_does_not_hold(bool isAnotherEventInItsPlace)
    {
        _resolveKey = _ => ChildOf("another-document");
        _readEvent = () => isAnotherEventInItsPlace ? _event with { Context = _event.Context with { SequenceNumber = 1, EventSourceId = "another-source" } } : null;
        var future = AddWaiting(1, TimeSpan.Zero);
        _waiting[0] = future with { EventSequenceId = null };

        await Handle(_parentEventType);

        _reported.ShouldEqual([(future.Id, isAnotherEventInItsPlace ? ParkReason.EventSequenceChanged : ParkReason.EventNotFound)]);
    }

    [Fact]
    public async Task should_report_a_reference_to_an_event_that_is_missing()
    {
        var future = AddWaitingReference(1, EventSequenceId.Log);

        await Handle(_unrelatedEventType);

        _reported.ShouldEqual([(future.Id, ParkReason.EventNotFound)]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_report_a_reference_to_a_number_that_holds_another_event(bool isAnotherType)
    {
        var context = _event.Context with { SequenceNumber = 1 };
        _readEvent = () => _event with
        {
            Context = isAnotherType ? context with { EventType = _unrelatedEventType } : context with { EventSourceId = "another-source" }
        };
        var future = AddWaitingReference(1, EventSequenceId.Log);

        await Handle(_unrelatedEventType);

        _reported.ShouldEqual([(future.Id, ParkReason.EventNotFound)]);
    }

    [Fact]
    public async Task should_report_a_reference_the_projection_supplies_no_keys_for()
    {
        _resolveKey = _ => KeyResolverResult.Unresolvable();
        _readEvent = () => _event with { Context = _event.Context with { SequenceNumber = 1 } };
        var future = AddWaitingReference(1, EventSequenceId.Log);

        await Handle(_unrelatedEventType);

        _reported.ShouldEqual([(future.Id, ParkReason.RoutingInputsNotFound)]);
    }

    [Fact]
    public async Task should_not_report_a_reference_whose_event_cannot_be_read()
    {
        _readEvent = () => throw new InvalidOperationException();
        AddWaitingReference(1, EventSequenceId.Log);

        await Handle(_unrelatedEventType);

        _reported.ShouldBeEmpty();
        _waiting.Count.ShouldEqual(1);
    }

    [Fact]
    public async Task should_not_report_it_during_a_replay()
    {
        AddWaiting(1, TimeSpan.Zero, "removed-children");

        await Handle(_unrelatedEventType, EventObservationState.Replay);

        _reported.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_report_it_when_a_replay_retries_an_event()
    {
        AddWaiting(1, TimeSpan.Zero, "removed-children");

        await RetryDuringAReplay(_unrelatedEventType);

        _reported.ShouldBeEmpty();
    }
}
