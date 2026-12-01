// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_a_connected_handler_needs_the_services_after_the_session_dropped : given.a_connection_with_several_endpoints
{
    protected override int ConnectTimeout => 1;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];

    bool _handlerGotTheServices;
    Exception _handlerError;
    Task _connecting;

    void Establish()
    {
        _streams[_a] = Healthy;
        _lifecycle.Connected().Returns(_ =>
        {
            _isConnected = true;
            return Task.Run(() =>
            {
                // The watchdog drops the session while the registration is still running; the registration then asks for the
                // services, which used to wait for the connect lock held by the attempt that is waiting for this very handler.
                _isConnected = false;
                try
                {
                    var services = ((IChronicleServicesAccessor)_connection).Services;
                    _handlerGotTheServices = services is not null;
                }
                catch (Exception ex)
                {
                    _handlerError = ex;
                }
            });
        });
        _isConnected = false;
    }

    async Task Because()
    {
        _connecting = StartConnecting();
        await _connecting.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_give_the_handler_the_services_of_the_attempt() => _handlerGotTheServices.ShouldBeTrue();
    [Fact] void should_not_fail_the_handler() => _handlerError.ShouldBeNull();
    [Fact] void should_not_wait_for_the_connect_lock() => _logger.Messages.ShouldNotContain(_ => _.StartsWith("Gave up waiting"));
}
