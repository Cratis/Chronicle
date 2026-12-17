// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_the_caller_cancels_during_a_probe : given.two_silos
{
    readonly TaskCompletionSource<bool> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception _error;
    IConnectedClients? _sharedResult;

    void Establish() => _firstClients.IsConnected(_connection).Returns(_answer.Task);

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var lookup = ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, TimeSpan.FromSeconds(1), new given.ManualTimeProvider(), cancellation.Token);
        var sharedLookup = ConnectedClientsLocator.Find(_grainFactory, _first, _connection);
        await cancellation.CancelAsync();
        _error = await Catch.Exception(() => lookup.WaitAsync(TimeSpan.FromSeconds(5)));
        _answer.SetResult(true);
        _sharedResult = await sharedLookup.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_cancel_the_callers_wait() => (_error is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_let_the_shared_lookup_finish() => _sharedResult.ShouldEqual(_firstClients);
}
