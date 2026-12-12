// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_running_the_safety_net;

public class given_a_dormant_reducer : given.a_queue_with_an_unsubscribed_instance
{
    readonly TaskCompletionSource<Task> _firstWake = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected async Task<Task> StartSafetyNetWake()
    {
        _clock.Advance(TimeSpan.FromSeconds(SafetyNetSeconds));
        await _queue.RunDormantSafetyNet();
        return await _firstWake.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    void Establish()
    {
        _definitions[0] = _definitions[0] with { Type = ObserverType.Reducer };
        _tails[_eventType.Id] = 7;

        // The queue reader is already running. Start subsequent wake work inline so draining an append is enough to
        // observe any wake it issued, but retain the first wake's completion to control an in-flight RPC.
        _taskFactory.Run(Arg.Any<Func<Task>>()).Returns(call =>
        {
            var work = call.Arg<Func<Task>>()();
            _firstWake.TrySetResult(work);
            return work;
        });
    }
}
