// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using Moq;
using Orleans.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.when_writing_state;

public class and_the_snapshot_revision_conflicts : given.a_live_observer_with_guarded_state
{
    ObserverStateRevision _winningRevision;
    ObserverStateRevision _finalRevision;
    Exception? _error;
    int _writeAttemptsBeforeConflict;

    async Task Establish()
    {
        var current = await _guarded.GetVersioned(_observerId);
        var otherWriter = await _guarded.Save(current.State with { LastHandledEventSequenceNumber = 42 }, _observerKey.EventSequenceId, current.Revision);
        _winningRevision = otherWriter.Revision!;
    }

    async Task Because()
    {
        _writeAttemptsBeforeConflict = _snapshotStorage.WriteAttempts;
        _error = await Catch.Exception(() => _observer.SetHandledStats(1));
        await _observer.SetHandledStats(2);
        await _observer.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.ApplicationRequested, "Spec"), default);
        _finalRevision = (await _guarded.GetVersioned(_observerId)).Revision;
    }

    [Fact] void should_fail_the_stale_save() => _error.ShouldBeOfExactType<InconsistentStateException>();
    [Fact] void should_request_deactivation() => _silo.GrainRuntime.Mock.Verify(runtime => runtime.DeactivateOnIdle(It.IsAny<IGrainContext>()), Times.Once);
    [Fact] void should_preserve_the_winning_revision() => _finalRevision.ShouldEqual(_winningRevision);
    [Fact] void should_not_attempt_another_write_even_during_teardown() => _snapshotStorage.WriteAttempts.ShouldEqual(_writeAttemptsBeforeConflict + 1);
}
