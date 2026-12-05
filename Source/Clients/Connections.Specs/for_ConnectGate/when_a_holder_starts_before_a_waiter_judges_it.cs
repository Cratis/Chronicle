// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectGate;

public class when_a_holder_starts_before_a_waiter_judges_it : Specification
{
    readonly ManualTimeProvider _time = new();
    readonly ConnectGate _gate = new();
    TimeSpan? _retired;

    async Task Because()
    {
        await _gate.Semaphore.WaitAsync();

        // A waiter saw the lock held with no attempt long ago, then the holder got to run.
        _gate.RetireIfStuck(_time, TimeSpan.FromMinutes(6), TimeSpan.FromSeconds(60));
        _time.Advance(TimeSpan.FromSeconds(61));
        _gate.TryStartAttempt(_time);
        _retired = _gate.RetireIfStuck(_time, TimeSpan.FromMinutes(6), TimeSpan.FromSeconds(60));
    }

    [Fact] void should_judge_it_by_the_bound_of_a_started_attempt() => _retired.ShouldBeNull();
    [Fact] void should_not_retire_it() => _gate.IsRetired.ShouldBeFalse();
}
