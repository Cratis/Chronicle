// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectGate;

public class when_a_holder_resumes_after_its_generation_was_retired : Specification
{
    readonly ManualTimeProvider _time = new();
    readonly ConnectGate _gate = new();
    TimeSpan? _retired;
    bool _started;

    async Task Because()
    {
        await _gate.Semaphore.WaitAsync();
        _gate.RetireIfStuck(_time, TimeSpan.FromMinutes(6), TimeSpan.FromSeconds(60));
        _time.Advance(TimeSpan.FromSeconds(61));
        _retired = _gate.RetireIfStuck(_time, TimeSpan.FromMinutes(6), TimeSpan.FromSeconds(60));
        _started = _gate.TryStartAttempt(_time);
    }

    [Fact] void should_retire_the_generation_held_without_an_attempt_past_the_bound() => _retired.ShouldNotBeNull();
    [Fact] void should_not_let_the_holder_start() => _started.ShouldBeFalse();
}
