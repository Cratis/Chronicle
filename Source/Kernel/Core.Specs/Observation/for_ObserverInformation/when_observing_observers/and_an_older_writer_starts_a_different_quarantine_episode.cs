// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverInformation.when_observing_observers;

public class and_an_older_writer_starts_a_different_quarantine_episode : given.observed_streams
{
    void Because()
    {
        var episode = Guid.NewGuid();
        var state = ObserverState.Empty with
        {
            Identifier = "first",
            RunningState = ObserverRunningState.Quarantined,
            QuarantineEpisodeId = episode,
            QuarantineReasonEpisodeId = episode,
            QuarantineReason = ObserverQuarantineReason.CursorAheadOfTail
        };
        _states.OnNext([state]);
        _states.OnNext([state with { QuarantineEpisodeId = Guid.NewGuid() }]);
    }

    [Fact] void should_report_the_reason_for_the_current_episode() =>
        _emissions[^2].Single().QuarantineReason.ShouldEqual(ObserverQuarantineReason.CursorAheadOfTail);

    [Fact] void should_not_report_the_previous_episodes_reason_for_the_new_episode() =>
        _emissions[^1].Single().QuarantineReason.ShouldEqual(ObserverQuarantineReason.None);
}
