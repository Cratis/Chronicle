// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_a_probe_outlasts_the_window : given.two_silos
{
    readonly TaskCompletionSource<bool> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IConnectedClients? _result;
    bool _completedEarly;

    void Establish() => _secondClients.IsConnected(_connection).Returns(_answer.Task);

    async Task Because()
    {
        var timeProvider = new given.ManualTimeProvider();
        var window = TimeSpan.FromMilliseconds(100);
        var lookup = ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, window, timeProvider);
        try
        {
            _completedEarly = lookup.IsCompleted;
            timeProvider.Advance(window);
            _result = await lookup.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        }
        finally
        {
            _answer.SetResult(false);
        }
    }

    [Fact] void should_wait_for_the_probe_until_the_window_ends() => _completedEarly.ShouldBeFalse();
    [Fact] void should_find_nothing_without_waiting_for_the_probe_to_finish() => _result.ShouldBeNull();
}
