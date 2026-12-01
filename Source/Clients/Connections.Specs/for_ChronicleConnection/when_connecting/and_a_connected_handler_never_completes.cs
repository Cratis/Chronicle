// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_a_connected_handler_never_completes : given.a_connection_with_several_endpoints
{
    protected override int ConnectTimeout => 1;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];
    protected override TimeSpan ConnectedHandlersTimeout => TimeSpan.FromSeconds(1);

    Task _connecting;
    Exception _laterCaller;

    void Establish()
    {
        _streams[_a] = Healthy;
        var attempts = 0;
        _lifecycle.Connected().Returns(_ =>
        {
            _isConnected = true;
            return Interlocked.Increment(ref attempts) == 1 ? new TaskCompletionSource().Task : Task.CompletedTask;
        });

        // Configuring the substitute ran the previous setup once, which flagged it connected.
        _isConnected = false;
    }

    async Task Because()
    {
        _connecting = StartConnecting();

        // The handler is still running, so the attempt keeps the connect lock until its time runs out.
        await _connecting.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // The session drops while the handler hangs, so the lifecycle is no longer connected.
        _isConnected = false;
        _laterCaller = await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
    }

    [Fact] void should_release_the_connect_lock_when_the_handlers_have_had_their_time() => _connecting.IsCompletedSuccessfully.ShouldBeTrue();
    [Fact] void should_log_that_the_handlers_keep_running_in_the_background() => _logger.Messages.ShouldContain(_ => _.StartsWith("The connected handlers have not finished after 1 seconds"));
    [Fact] void should_let_a_later_caller_take_the_lock_and_connect_again() => _connectsPerServer[_a].ShouldEqual(2);
    [Fact] void should_not_leave_the_later_caller_waiting_for_the_lock() => _laterCaller.ShouldBeNull();
}
