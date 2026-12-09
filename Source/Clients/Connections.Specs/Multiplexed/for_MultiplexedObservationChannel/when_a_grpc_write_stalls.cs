// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel;

public class when_a_grpc_write_stalls : given.a_scripted_grpc_observation_call
{
    readonly TaskCompletionSource<Exception> _firstFailed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<Exception> _secondFailed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _delivered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    StatusCode[] _errors;

    async Task Because()
    {
        const int capacity = 2;
        var channel = new MultiplexedObservationChannel(Transport, NullLogger<MultiplexedObservationChannel>.Instance)
        {
            CoalesceDelay = TimeSpan.Zero,
            MaxMessagesPerWrite = 1,
            MaxPendingWrites = capacity
        };
        using var firstMessages = new Subject<ReactorMessage>();
        using var secondMessages = new Subject<ReactorMessage>();
        using var first = channel.ObserveReactor(firstMessages, CancellationToken.None)
            .Subscribe(_ => _delivered.TrySetResult(), error => _firstFailed.TrySetResult(error));
        using var second = channel.ObserveReactor(secondMessages, CancellationToken.None)
            .Subscribe(_ => { }, error => _secondFailed.TrySetResult(error));
        firstMessages.OnNext(new(new(new RegisterReactor { Reactor = new Contracts.Observation.Reactors.ReactorDefinition { ReactorId = "first" } })));
        var write = await _firstWrite.Task.WaitAsync(_deadline);

        // Responses can still be delivered while the first write is parked.
        _responses.Current.Returns(new MultiplexedServerMessage { StreamId = write.Messages.Single().StreamId, Sequence = 1, Reactor = new() });
        _deliverResponse.SetResult(true);
        await _delivered.Task.WaitAsync(_deadline);

        secondMessages.OnNext(new(new(new RegisterReactor { Reactor = new Contracts.Observation.Reactors.ReactorDefinition { ReactorId = "second" } })));
        for (var i = 0; i < capacity; i++)
        {
            firstMessages.OnNext(new(new(new ReactorResult { DeliveryId = 1 })));
        }

        var failures = await Task.WhenAll(_firstFailed.Task, _secondFailed.Task).WaitAsync(_deadline);
        _errors = [.. failures.Cast<RpcException>().Select(_ => _.StatusCode)];
        await _disposedAfterCompletingRequests.Task.WaitAsync(_deadline);
    }

    [Fact] void should_fail_all_streams_as_exhausted() => _errors.ShouldEqual([StatusCode.ResourceExhausted, StatusCode.ResourceExhausted]);
    [Fact] void should_cancel_the_stuck_write() => _finishFirstWrite.Task.IsCanceled.ShouldBeTrue();
}
