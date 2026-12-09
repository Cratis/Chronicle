// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status.given;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_ChronicleClient.when_disposing;

public class and_a_store_is_still_opening : a_client_with_a_controlled_kernel
{
    readonly TaskCompletionSource _registeringEventTypes = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<CommandResult> _acceptEventTypes = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task<IEventStore> _opening;

    async Task Establish()
    {
        _options.ExplicitArtifacts
            .RegisterEventType<PlainEvent>()
            .RegisterReducer<UpdateOrder>("update-order")
            .RegisterReactor("on-order", reactor => reactor.On<PlainEvent>(_ => { }));
        _services.Reducers.Observe(Arg.Any<IObservable<ReducerMessage>>(), Arg.Any<CallContext>())
            .Returns(Observable.Never<ReduceOperationMessage>());
        _services.Reactors.Observe(Arg.Any<IObservable<ReactorMessage>>(), Arg.Any<CallContext>())
            .Returns(Observable.Never<EventsToObserve>());
        _services.EventTypes.RegisterEventTypes(Arg.Any<RegisterEventTypesRequest>()).Returns(_ =>
        {
            _registeringEventTypes.TrySetResult();
            return _acceptEventTypes.Task;
        });

        await _connection.Lifecycle.Connected().WaitAsync(_deadline, TimeProvider.System);
        _opening = Open();
        await Task.WhenAny(_registeringEventTypes.Task, _opening).Unwrap().WaitAsync(_deadline, TimeProvider.System);
        _opening.IsCompleted.ShouldBeFalse();
    }

    async Task Because()
    {
        await Task.Run(_client.Dispose).WaitAsync(_deadline, TimeProvider.System);

        // Complete the in-flight registration so both registries reach the point where they would open streams.
        AcceptEventTypes();
        await _opening.WaitAsync(_deadline, TimeProvider.System);
    }

    void Destroy() => AcceptEventTypes();

    void AcceptEventTypes() => _acceptEventTypes.TrySetResult(CommandResult.Success(Guid.NewGuid()));

    [Fact] void should_not_open_observation_streams() =>
        _services.Reducers.ReceivedCalls().Concat(_services.Reactors.ReceivedCalls()).ShouldBeEmpty();

    public record Order(string Name);

    public class UpdateOrder
    {
        public Order Reduce(PlainEvent @event, Order? current) => new(@event.Name);
    }
}
