// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_the_conclusion_write_fails_before_a_stale_report : given.an_observer_with_an_unfinished_replay
{
    Exception? _writeFailure;
    ulong _staleEpoch;

    async Task Establish()
    {
        _staleEpoch = _faultable.Persisted!.ObserverWideClaim!.Epoch.Value + 1;
        _faultable.FailNextWrite(new IOException("The conclusion was not stored"));
        _writeFailure = await FailToReportEndOfReplay();
    }

    async Task Because() => await _observer.Replayed(42UL, _staleEpoch, _replayJob);

    [Fact] void should_have_failed_the_conclusion_write() => _writeFailure.ShouldBeOfExactType<IOException>();
    [Fact] void should_not_let_the_stale_report_end_the_replay() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Replaying);
}
