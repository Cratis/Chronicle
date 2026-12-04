// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer;

public class when_a_new_start_arrives_while_others_are_queued : given.a_start_pacer
{
    bool _newcomerWaited;

    async Task Because()
    {
        var pacer = CreatePacer(1);
        var first = await pacer.Acquire(CancellationToken.None);
        var queued = pacer.Acquire(CancellationToken.None);
        first.Return();
        var newcomer = pacer.Acquire(CancellationToken.None);
        var next = await queued.WaitAsync(Deadline, TimeProvider.System);
        _newcomerWaited = !newcomer.IsCompleted;
        next.Return();
        (await newcomer.WaitAsync(Deadline, TimeProvider.System)).Return();
    }

    [Fact] void should_serve_the_queued_start_first() => _newcomerWaited.ShouldBeTrue();
}
