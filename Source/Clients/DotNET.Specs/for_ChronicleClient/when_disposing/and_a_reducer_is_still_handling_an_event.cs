// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_ChronicleClient.when_disposing;

public class and_a_reducer_is_still_handling_an_event : given.a_client_delivering_to_a_reducer
{
    Exception? _handlerError;
    bool _handlerExitedBeforeConnectionDisposal;

    void Establish() => _connection.When(_ => _.Dispose()).Do(_ => _handlerExitedBeforeConnectionDisposal = _gate.Exited.Task.IsCompleted);

    async Task Because()
    {
        await StartDelivery();
        var disposing = Task.Run(_client.Dispose);
        await _gate.Cancelled.Task.WaitAsync(_deadline, TimeProvider.System);
        Deliver("after-shutdown-started", 1);
        ReleaseHandler();
        await disposing.WaitAsync(_deadline, TimeProvider.System);
        _handlerError = await _gate.Exited.Task.WaitAsync(_deadline, TimeProvider.System);
    }

    [Fact] void should_cancel_the_in_flight_reduction() => _handlerError.ShouldBeOfExactType<OperationCanceledException>();

    [Fact] void should_not_deliver_operations_received_after_shutdown_starts() => Deliveries.ShouldEqual(1);

    [Fact] void should_drain_the_reduction_before_disposing_the_connection() => _handlerExitedBeforeConnectionDisposal.ShouldBeTrue();

    [Fact] void should_not_publish_a_result_for_the_cancelled_delivery() => HasPublishedResult().ShouldBeFalse();
}
