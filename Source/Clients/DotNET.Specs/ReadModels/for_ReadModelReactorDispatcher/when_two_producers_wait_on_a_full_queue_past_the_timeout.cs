// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactorDispatcher;

public class when_two_producers_wait_on_a_full_queue_past_the_timeout : Specification
{
    readonly TaskCompletionSource _firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly FrozenClock _clock = new();
    ILogger<ReadModelReactors> _logger;
    ReadModelReactorDispatcher _dispatcher;
    bool _bothWaited;
    bool _bothAdmitted;
    int _warnings;

    void Establish()
    {
        _logger = Substitute.For<ILogger<ReadModelReactors>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _dispatcher = new(1, 1, TimeSpan.FromMilliseconds(100), _logger, _clock);
    }

    async Task Because()
    {
        try
        {
            _dispatcher.Enqueue(KeyFor("first"), async () =>
            {
                _firstStarted.SetResult();
                await _releaseFirst.Task;
            });
            await _firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            _dispatcher.Enqueue(KeyFor("second"), () => Task.CompletedTask);

            var producers = new[] { "third", "fourth" }
                .Select(key => new Thread(() => _dispatcher.Enqueue(KeyFor(key), () => Task.CompletedTask)) { IsBackground = true })
                .ToArray();
            foreach (var producer in producers)
            {
                producer.Start();
            }

            // The clock stands still, so neither producer can time out once both have started waiting on the full queue.
            await _clock.BothStartedWaiting.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            _bothWaited = true;
            _clock.Advance(TimeSpan.FromSeconds(1));
            _bothAdmitted = producers.All(producer => producer.Join(TimeSpan.FromSeconds(10)));
            _warnings = _logger.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILogger.Log));
        }
        finally
        {
            _releaseFirst.TrySetResult();
        }
    }

    [Fact] void should_admit_both_producers_and_warn_once() => (_bothWaited, _bothAdmitted, _warnings).ShouldEqual((true, true, 1));

    void Destroy() => _dispatcher.Dispose();

    static ReadModelReactorDispatcher.Key KeyFor(string modelKey) => new(typeof(object), typeof(object), new ReadModelKey(modelKey));

    sealed class FrozenClock : TimeProvider
    {
        // Only a producer waiting for room reads the clock, and it does so under the dispatcher lock once it is waiting.
        const int Producers = 2;
        readonly ConcurrentDictionary<int, bool> _readers = new();
        readonly TaskCompletionSource _bothStartedWaiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        long _ticks;

        public Task BothStartedWaiting => _bothStartedWaiting.Task;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            if (_readers.TryAdd(Environment.CurrentManagedThreadId, true) && _readers.Count >= Producers)
            {
                _bothStartedWaiting.TrySetResult();
            }

            return Interlocked.Read(ref _ticks);
        }

        public void Advance(TimeSpan time) => Interlocked.Add(ref _ticks, time.Ticks);
    }
}
