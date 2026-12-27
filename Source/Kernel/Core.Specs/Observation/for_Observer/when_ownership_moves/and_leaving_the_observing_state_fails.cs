// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_leaving_the_observing_state_fails : given.an_observer_with_a_failing_leave
{
    readonly EventSequenceId _otherSequence = new("other-sequence");
    IGrainReminder _alertReminder;
    Exception? _callFailure;

    async Task Establish()
    {
        await _observer.RegisterOrUpdateReminder(Observer.AlertReminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        _alertReminder = await _observer.GetReminder(Observer.AlertReminderName);
    }

    async Task Because()
    {
        _writes.BeforeWrite = () =>
        {
            _definition.State = _definition.State with { EventSequenceId = _otherSequence };
            return Task.FromException(new ObserverKeyDoesNotMatchDefinition(_observerKey, _otherSequence));
        };

        _callFailure = await Catch.Exception(() => _observer
            .GrantObserverWideBeforeStart(ClaimHolderKind.ObserverCatchUp, 0UL)
            .WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
        var turn = _silo.TimerRegistry.FireAllAsync();
        await _leaving.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _leave.SetException(_failure);
        await Catch.Exception(() => turn.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
    }

    [Fact] void should_finish_the_call_that_found_the_move() => _callFailure.ShouldBeNull();
    [Fact] void should_still_unregister_the_alert_reminder() => _silo.ReminderRegistry.Mock.Verify(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), _alertReminder), Times.Once);
    [Fact] void should_still_request_deactivation() => _silo.GrainRuntime.Mock.Verify(runtime => runtime.DeactivateOnIdle(It.IsAny<IGrainContext>()), Times.Once);
}
