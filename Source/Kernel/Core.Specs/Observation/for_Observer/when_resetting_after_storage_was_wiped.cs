// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.DevelopmentTools;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_resetting_after_storage_was_wiped : given.a_live_observer_with_guarded_state
{
    ObserverStateRevision _revision;

    int _writesBeforeReset;

    async Task Establish()
    {
        _silo.AddService(ObserverDevelopmentResetPermission.Granted);
        await _guarded.Delete(_observerId);
        _writesBeforeReset = _snapshotStorage.WriteAttempts;
    }

    async Task Because()
    {
        await _observer.ResetForDevelopment();
        await _observer.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.ApplicationRequested, "Development reset"), default);
        _revision = (await _guarded.GetVersioned(_observerId)).Revision;
    }

    [Fact] void should_not_attempt_to_publish_the_discarded_snapshot() => _snapshotStorage.WriteAttempts.ShouldEqual(_writesBeforeReset);
    [Fact] void should_leave_the_deleted_snapshot_absent() => _revision.ShouldEqual(ObserverStateRevision.Absent);
}
