// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactorDispatcher;

public class when_two_producers_wait_on_a_full_queue_past_the_timeout : Specification
{
    static readonly TimeSpan _pendingWaitTimeout = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _watchdog = TimeSpan.FromSeconds(10);

    readonly TaskCompletionSource _firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly QueueWaitClock _clock = new();
    ILogger<ReadModelReactors> _logger;
    ReadModelReactorDispatcher _dispatcher;
    bool _bothWaited;
    bool _bothAdmitted;
    int _warnings;

    void Establish()
    {
        _logger = Substitute.For<ILogger<ReadModelReactors>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);

        // Longer than the spec's watchdog: the first producer must wake on the dispatcher's pulse, not a real timeout.
        _dispatcher = new(1, 1, _pendingWaitTimeout, _logger, _clock);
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
            await _firstStarted.Task.WaitAsync(_watchdog, TimeProvider.System);
            _dispatcher.Enqueue(KeyFor("second"), () => Task.CompletedTask);

            _clock.StartTrackingProducers();
            var producers = new[] { "third", "fourth" }
                .Select(key => Task.Factory.StartNew(
                    () => _dispatcher.Enqueue(KeyFor(key), () => Task.CompletedTask),
                    CancellationToken.None,
                    TaskCreationOptions.LongRunning,
                    TaskScheduler.Default))
                .ToArray();

            await _clock.BothStartedWaiting.WaitAsync(_watchdog, TimeProvider.System);
            _bothWaited = true;
            await Task.WhenAll(producers).WaitAsync(_watchdog, TimeProvider.System);
            _bothAdmitted = true;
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

    sealed class QueueWaitClock : TimeProvider
    {
        readonly HashSet<int> _producers = [];
        readonly TaskCompletionSource _bothStartedWaiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool _trackingProducers;

        public Task BothStartedWaiting => _bothStartedWaiting.Task;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            // Ignore the priming enqueues and give both waiting producers the same starting timestamp.
            if (!_trackingProducers || _producers.Add(Environment.CurrentManagedThreadId) || _producers.Count < 2)
            {
                return 0;
            }

            // Clock reads hold the dispatcher lock, so the first producer has released it to wait.
            // Expire on the second producer's elapsed-time read so it can wake the first without a real timeout.
            _bothStartedWaiting.TrySetResult();
            return _pendingWaitTimeout.Ticks + TimeSpan.TicksPerSecond;
        }

        public void StartTrackingProducers() => _trackingProducers = true;
    }
}
