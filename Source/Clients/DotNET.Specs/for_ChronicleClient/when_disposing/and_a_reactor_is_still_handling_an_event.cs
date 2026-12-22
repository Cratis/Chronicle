// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Sequences;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_ChronicleClient.when_disposing;

public class and_a_reactor_is_still_handling_an_event : given.a_client_delivering_to_a_reactor
{
    Exception? _handlerError;
    int _connectionDisposed;
    bool _handlerExitedBeforeConnectionDisposal;

    void Establish()
    {
        _connection.When(_ => _.Dispose()).Do(_ =>
        {
            _handlerExitedBeforeConnectionDisposal = _exited.Task.IsCompleted;
            Volatile.Write(ref _connectionDisposed, 1);
        });
        _services.Sequences.FromSequenceNumber(Arg.Any<FromSequenceNumberRequest>(), Arg.Any<CallContext>())
            .Returns(_ => Volatile.Read(ref _connectionDisposed) == 0
                ? QueryResult<IEnumerable<AppendedEventResponse>>.Success(Guid.Empty, [])
                : throw new ObjectDisposedException("gRPC channel"));
    }

    async Task Because()
    {
        await StartDelivery();
        var disposing = Task.Run(_client.Dispose);
        await _cancelled.Task.WaitAsync(_deadline, TimeProvider.System);
        Deliver("after-shutdown-started", 1);
        ReleaseHandler();
        await disposing.WaitAsync(_deadline, TimeProvider.System);
        _handlerError = await _exited.Task.WaitAsync(_deadline, TimeProvider.System);
    }

    protected override Task FinishHandling() => _eventStore.EventLog.GetFromSequenceNumber(0);

    [Fact] void should_let_the_handler_observe_cancellation_instead_of_a_disposed_channel() =>
        _handlerError.ShouldBeOfExactType<OperationCanceledException>();

    [Fact] void should_not_deliver_events_received_after_shutdown_starts() => _deliveries.ShouldEqual(1);

    [Fact] void should_drain_the_handler_before_disposing_the_connection() => _handlerExitedBeforeConnectionDisposal.ShouldBeTrue();
}
