// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_disposing;

public class while_a_caller_waits_for_the_connect_lock : given.a_connection_with_several_endpoints
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(10);
    Exception _waiter;
    Exception _holderReleasing;

    async Task Because()
    {
        var gate = (ConnectGate)typeof(ChronicleConnection).GetField("_connectGate", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(_connection)!;
        await gate.Semaphore.WaitAsync().WaitAsync(_deadline, TimeProvider.System);

        // On the default scheduler Connect enters the wait before returning its task.
        var waiting = await Task.Factory.StartNew(() => _connection.Connect(), CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default)
            .WaitAsync(_deadline, TimeProvider.System);
        await _cancellation.CancelAsync();
        _connection.Dispose();

        _holderReleasing = Catch.Exception(() => gate.Semaphore.Release());
        _waiter = await Catch.Exception(() => waiting.WaitAsync(_deadline, TimeProvider.System));
    }

    [Fact] void should_cancel_the_waiter() => (_waiter is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_let_the_holder_release_the_lock() => _holderReleasing.ShouldBeNull();
}
