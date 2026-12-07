// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_a_legacy_quarantine_has_no_episode : given.an_observer_with_a_persisted_cursor
{
    protected override ObserverRunningState PersistedRunningState => ObserverRunningState.Quarantined;

    [Fact] void should_record_the_cursor_reason_against_the_assigned_episode() =>
        (_stateStorage.State.QuarantineReason, _stateStorage.State.QuarantineReasonEpisodeId)
        .ShouldEqual((ObserverQuarantineReason.CursorAheadOfTail, (Guid?)_stateStorage.State.QuarantineEpisodeId!.Value));
}
