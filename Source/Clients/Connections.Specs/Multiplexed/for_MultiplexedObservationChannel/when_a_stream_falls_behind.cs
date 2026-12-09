// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Grpc.Core;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel;

public class when_a_stream_falls_behind : given.a_channel_over_a_scripted_kernel
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(10);
    readonly Subject<ReactorMessage> _slowMessages = new();
    readonly Subject<ReactorMessage> _otherMessages = new();
    readonly TaskCompletionSource _callbackEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseCallback = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<ulong> _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<string> _otherDelivery = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<Exception> _slowError = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IDisposable _slow;
    IDisposable _other;
    int _slowDeliveries;
    ulong _closedStream;
    string _deliveredPartition;
    Exception _error;

    protected override int MaxPendingDeliveriesPerStream => 2;

    protected override void OnWrite(MultiplexedClientMessage write)
    {
        foreach (var message in write.Messages.Where(_ => _.Close))
        {
            _closed.TrySetResult(message.StreamId);
        }
    }

    async Task Because()
    {
        _slow = _channel.ObserveReactor(_slowMessages, CancellationToken.None).Subscribe(
            _ =>
            {
                _slowDeliveries++;
                _callbackEntered.TrySetResult();
                _releaseCallback.Task.WaitAsync(_deadline).GetAwaiter().GetResult();
            },
            error => _slowError.TrySetResult(error));
        _other = _channel.ObserveReactor(_otherMessages, CancellationToken.None).Subscribe(
            message => _otherDelivery.TrySetResult(message.Partition),
            error => _otherDelivery.TrySetException(error));
        _slowMessages.OnNext(Register("slow"));
        _otherMessages.OnNext(Register("other"));
        var call = _calls.Single();

        try
        {
            await Task.Run(() => call.OnNext(ToDeliver(1, 1, "slow"))).WaitAsync(_deadline);
            await _callbackEntered.Task.WaitAsync(_deadline);
            await Task.Run(() =>
            {
                for (ulong sequence = 2; sequence <= 4; sequence++)
                {
                    call.OnNext(ToDeliver(1, sequence, "slow"));
                }
                call.OnNext(ToDeliver(2, 1, "other"));
            }).WaitAsync(_deadline);
            _closedStream = await _closed.Task.WaitAsync(_deadline);
            _deliveredPartition = await _otherDelivery.Task.WaitAsync(_deadline);
        }
        finally
        {
            _releaseCallback.TrySetResult();
        }

        _error = await _slowError.Task.WaitAsync(_deadline);
    }

    void Destroy()
    {
        _slow?.Dispose();
        _other?.Dispose();
        _slowMessages.Dispose();
        _otherMessages.Dispose();
    }

    [Fact] void should_write_a_close_for_the_slow_stream() => _closedStream.ShouldEqual(1UL);
    [Fact] void should_deliver_to_the_other_stream_without_waiting_for_the_slow_observer() => _deliveredPartition.ShouldEqual("other");
    [Fact] void should_fail_the_slow_stream_as_exhausted() => ((RpcException)_error).StatusCode.ShouldEqual(StatusCode.ResourceExhausted);
    [Fact] void should_discard_pending_deliveries_after_overflow() => _slowDeliveries.ShouldEqual(1);

    static MultiplexedServerMessage ToDeliver(ulong streamId, ulong sequence, string partition) => new()
    {
        StreamId = streamId,
        Sequence = sequence,
        Reactor = new() { Partition = partition }
    };
}
