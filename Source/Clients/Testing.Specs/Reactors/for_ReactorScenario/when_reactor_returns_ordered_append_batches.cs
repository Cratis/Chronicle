// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Chronicle.Testing.Events;
using Cratis.Chronicle.Testing.EventSequences.for_EventScenario;

namespace Cratis.Chronicle.Testing.Reactors.for_ReactorScenario;

public class when_reactor_returns_ordered_append_batches : Specification
{
    readonly EventSourceId _source = EventSourceId.New();
    Defaults _defaults;
    ReactorScenario<OrderedReactor> _scenario;
    IReadOnlyList<EventTypeId> _appended;

    void Establish()
    {
        var artifacts = Substitute.For<IClientArtifactsProvider>();
        artifacts.EventTypes.Returns([typeof(ReservationMade), typeof(SubscriptionActivated), typeof(MemberActivityRecorded)]);
        artifacts.UniqueEventTypeConstraints.Returns([typeof(SubscriptionActivated)]);
        _defaults = new Defaults(artifacts);
        var handlers = new ReactorSideEffectHandlers(new KnownInstancesOf<IReactorSideEffectHandler>([new AppendBatchesResultHandler()]));
        _scenario = new(_defaults, sideEffectHandlers: handlers, eventStore: _defaults.EventStore);
    }

    async Task Because()
    {
        var occurrence = await _scenario.Given.ForEventSource(_source).History(new ReservationMade("member"));
        await _scenario.Redeliver(occurrence);
        await _scenario.Redeliver(occurrence);
        var events = await _defaults.EventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First);
        _appended = events.Select(@event => @event.Context.EventType.Id).ToArray();
    }

    void Destroy()
    {
        _scenario.Dispose();
        ((EventStoreForTesting)_defaults.EventStore).Dispose();
    }

    [Fact] void should_commit_the_first_batch_only_once_and_nothing_from_rejected_or_later_batches() =>
        _appended.Single().ShouldEqual(typeof(SubscriptionActivated).GetEventType().Id);

    [Fact] void should_report_the_same_batch_positions_on_redelivery_without_attempting_later_batches() =>
        _scenario.AppendBatchOutcomes.Select(outcome => outcome.BatchIndex).ShouldEqual([0, 1, 2, 0, 1, 2]);

    [Fact] void should_report_the_first_batch_as_already_appended_on_redelivery()
    {
        var outcomes = _scenario.AppendBatchOutcomes.Where(outcome => outcome.BatchIndex == 0);
        outcomes.Select(outcome => outcome.Result!.Outcomes.Single()).ShouldEqual([AppendOutcome.Appended, AppendOutcome.AlreadyAppended]);
    }

    [Fact] void should_report_no_append_result_for_empty_batches() =>
        _scenario.AppendBatchOutcomes.Where(outcome => outcome.BatchIndex == 1).All(outcome => outcome.Result is null).ShouldBeTrue();

    [Fact] void should_report_the_constraint_violation_from_the_rejected_batch_on_each_delivery() =>
        _scenario.AppendBatchOutcomes.Where(outcome => outcome.BatchIndex == 2)
            .Select(outcome => outcome.Result!.ConstraintViolations.Single().ConstraintName.Value)
            .ShouldEqual([SubscriptionActivated.ConstraintName, SubscriptionActivated.ConstraintName]);

    class OrderedReactor : IReactor
    {
        public AppendBatches React(ReservationMade _) => AppendBatches.Of(
            [new SubscriptionActivated("pro")],
            [],
            [new MemberActivityRecorded(), new SubscriptionActivated("basic")],
            [new MemberActivityRecorded()]);
    }
}
