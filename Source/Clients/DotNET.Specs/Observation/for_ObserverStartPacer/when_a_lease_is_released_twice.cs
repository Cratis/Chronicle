// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer;

public class when_a_lease_is_released_twice : given.a_start_pacer
{
    bool _thirdWaited;

    async Task Because()
    {
        var pacer = CreatePacer(1);
        var first = await pacer.Acquire(CancellationToken.None);
        var second = pacer.Acquire(CancellationToken.None);
        first.Return();
        first.Release();
        var third = pacer.Acquire(CancellationToken.None);
        var next = await second.WaitAsync(Deadline, TimeProvider.System);
        _thirdWaited = !third.IsCompleted;
        next.Return();
        (await third.WaitAsync(Deadline, TimeProvider.System)).Return();
    }

    [Fact] void should_free_one_permit_only() => _thirdWaited.ShouldBeTrue();
}
