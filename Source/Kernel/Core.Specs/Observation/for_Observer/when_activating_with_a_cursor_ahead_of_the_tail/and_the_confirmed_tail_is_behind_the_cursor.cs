// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_the_confirmed_tail_is_behind_the_cursor : given.an_observer_with_a_persisted_cursor
{
    [Fact] async Task should_enter_quarantine() => (await _observer.GetCurrentState()).ShouldBeOfExactType<QuarantinedObserver>();
    [Fact] void should_record_why_the_observer_is_quarantined() => _stateStorage.State.QuarantineReason.ShouldEqual(ObserverQuarantineReason.CursorAheadOfTail);
    [Fact] void should_bind_the_reason_to_the_quarantine_episode() =>
        _stateStorage.State.QuarantineReasonEpisodeId.ShouldEqual((Guid?)_stateStorage.State.QuarantineEpisodeId!.Value);
    [Fact] void should_keep_the_persisted_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)101UL);
    [Fact] void should_not_start_a_catch_up_job() => CheckDidNotStartCatchupJob();
}
