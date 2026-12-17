// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_a_probe_faults_after_the_window : given.two_silos
{
    readonly SiloUnavailableException _failure = new("The registry is unavailable");
    TaskCompletionSource<bool>? _answer;
    int _unobserved;

    void Establish()
    {
        _answer = new();
        _firstClients.IsConnected(_connection).Returns(_ => _answer!.Task);
        TaskScheduler.UnobservedTaskException += OnUnobserved;
    }

    async Task Because()
    {
        await Task.Run(async () =>
        {
            var timeProvider = new given.ManualTimeProvider();
            var window = TimeSpan.FromMilliseconds(100);
            var lookup = ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, window, timeProvider);
            timeProvider.Advance(window);
            await lookup.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);

            // Without a captured synchronization context, the probe's continuations can run inline.
            _answer!.SetException(_failure);
            _answer = null;
        });

        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    void Destroy()
    {
        TaskScheduler.UnobservedTaskException -= OnUnobserved;
        _answer?.TrySetResult(false);
    }

    void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        if (args.Exception.InnerExceptions.Any(_ => ReferenceEquals(_, _failure)))
        {
            Interlocked.Increment(ref _unobserved);
        }
    }

    [Fact] void should_observe_the_late_probe_fault() => Volatile.Read(ref _unobserved).ShouldEqual(0);
}
