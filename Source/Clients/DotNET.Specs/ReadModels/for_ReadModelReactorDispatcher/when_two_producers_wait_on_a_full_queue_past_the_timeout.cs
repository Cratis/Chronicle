// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactorDispatcher;

public class when_two_producers_wait_on_a_full_queue_past_the_timeout : Specification
{
    readonly TaskCompletionSource _firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ILogger<ReadModelReactors> _logger;
    ReadModelReactorDispatcher _dispatcher;
    bool _bothWaited;
    bool _bothAdmitted;
    int _warnings;

    void Establish()
    {
        _logger = Substitute.For<ILogger<ReadModelReactors>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _dispatcher = new(1, 1, TimeSpan.FromSeconds(1), _logger, TimeProvider.System);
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
            await _firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            _dispatcher.Enqueue(KeyFor("second"), () => Task.CompletedTask);

            var producers = new[] { "third", "fourth" }
                .Select(key => new Thread(() => _dispatcher.Enqueue(KeyFor(key), () => Task.CompletedTask)) { IsBackground = true })
                .ToArray();
            foreach (var producer in producers)
            {
                producer.Start();
            }

            // Both producers must be parked on the full queue before the first one times out.
            _bothWaited = SpinWait.SpinUntil(
                () => producers.All(producer => producer.ThreadState.HasFlag(ThreadState.WaitSleepJoin)),
                TimeSpan.FromMilliseconds(800));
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
}
