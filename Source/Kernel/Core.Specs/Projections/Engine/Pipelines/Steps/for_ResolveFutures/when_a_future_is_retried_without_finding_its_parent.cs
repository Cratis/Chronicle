// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

/// <summary>
/// A retry has failed when an event that can create the parent was handled, and the parent was still not found.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_future_is_retried_without_finding_its_parent : given.futures_that_can_be_parked
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_report_it_once_it_has_reached_the_park_age(bool isUnresolvable)
    {
        if (isUnresolvable) _resolveKey = _ => KeyResolverResult.Unresolvable();
        var future = AddWaiting(1, _parkAge);

        await Handle(_parentEventType);

        _reported.ShouldEqual([(future.Id, ParkReason.RetryFailedAfterAge)]);
    }

    [Fact]
    public async Task should_not_report_it_before_the_park_age()
    {
        AddWaiting(1, _parkAge - TimeSpan.FromSeconds(1));

        await Handle(_parentEventType);

        _reported.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_report_it_for_an_event_that_cannot_create_the_parent()
    {
        AddWaiting(1, _parkAge * 2);

        await Handle(_unrelatedEventType);

        _reported.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_report_it_when_the_parent_is_in_another_document()
    {
        _resolveKey = _ => ChildOf("the-document-of-the-parent");
        AddWaiting(1, _parkAge * 2);

        await Handle(_parentEventType);

        _reported.ShouldBeEmpty();
        _waiting.Count.ShouldEqual(1);
    }

    [Fact]
    public async Task should_not_report_it_when_the_search_for_the_parent_fails()
    {
        _resolveKey = _ => throw new InvalidOperationException();
        AddWaiting(1, _parkAge * 2);

        await Handle(_parentEventType);

        _reported.ShouldBeEmpty();
        _waiting.Count.ShouldEqual(1);
    }

    [Fact]
    public async Task should_not_report_it_during_a_replay()
    {
        AddWaiting(1, _parkAge * 2);

        await Handle(_parentEventType, EventObservationState.Replay);

        _reported.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_report_it_when_a_replay_retries_an_event()
    {
        AddWaiting(1, _parkAge * 2);

        await RetryDuringAReplay(_parentEventType);

        _reported.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_report_it_while_parking_is_disabled()
    {
        _parking = ParkingWith(enabled: false);
        CreateStep();
        AddWaiting(1, _parkAge * 2);

        await Handle(_parentEventType);

        _reported.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_report_it_while_a_silo_cannot_park()
    {
        RunTheClusterAt(ClusterReleaseBoundary.ProjectionFutureReferences);
        AddWaiting(1, _parkAge * 2);

        await Handle(_parentEventType);

        _reported.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_report_one_that_is_resolved_after_another_was()
    {
        var retries = 0;
        _resolveKey = @event => @event.Context.SequenceNumber == 1 && ++retries == 1 ? KeyResolverResult.Unresolvable() : ChildOf("another-document");
        AddWaiting(1, _parkAge * 2);
        AddWaiting(2, _parkAge * 2);

        await Handle(_parentEventType);

        _reported.ShouldBeEmpty();
        _waiting.ShouldBeEmpty();
    }
}
