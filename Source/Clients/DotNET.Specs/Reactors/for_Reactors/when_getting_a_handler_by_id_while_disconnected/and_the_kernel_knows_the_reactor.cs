// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Reactors;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_getting_a_handler_by_id_while_disconnected;

public class and_the_kernel_knows_the_reactor : given.a_reactor_reconnecting_asynchronously
{
    static readonly ReactorId _reactorId = "remote-reactor";
    bool _completedWhileDisconnected;
    IReactorHandler _handler;

    void Establish()
    {
        _reconnectedReactors.HasReactor(Arg.Any<HasReactorRequest>(), Arg.Any<CallContext>())
            .Returns(new HasReactorResponse { Exists = true, EventSequenceId = "remote-sequence" });
        _servicesAccessor.ClearReceivedCalls();
    }

    async Task Because()
    {
        var lookup = await Task.Factory.StartNew(
            () => _reactors.GetHandlerById(_reactorId, CancellationToken.None),
            CancellationToken.None,
            TaskCreationOptions.None,
            TaskScheduler.Default).WaitAsync(Deadline);
        _completedWhileDisconnected = lookup.IsCompleted;

        _connectionEstablished.SetResult(_reconnectedServices);
        _handler = await lookup.WaitAsync(Deadline);
    }

    [Fact] void should_return_control_while_disconnected() => _completedWhileDisconnected.ShouldBeFalse();
    [Fact] void should_not_use_the_blocking_services_accessor() => _ = _servicesAccessor.DidNotReceive().Services;
    [Fact] void should_return_the_remote_handler() => _handler.Id.ShouldEqual(_reactorId);
}
