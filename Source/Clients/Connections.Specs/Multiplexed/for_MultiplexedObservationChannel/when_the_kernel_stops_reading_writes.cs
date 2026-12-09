// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Grpc.Core;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel;

public class when_the_kernel_stops_reading_writes : given.a_channel_over_a_kernel_not_reading_writes
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(10);
    readonly Subject<ReactorMessage> _firstMessages = new();
    readonly Subject<ReactorMessage> _secondMessages = new();
    readonly Subject<ReactorMessage> _laterMessages = new();
    readonly TaskCompletionSource<Exception> _firstFailed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<Exception> _secondFailed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IDisposable _first;
    IDisposable _second;
    IDisposable _later;
    Exception _firstError;
    Exception _secondError;
    int _callsBeforeOverflow;

    protected override int MaxPendingWrites => 2;

    async Task Because()
    {
        _first = _channel.ObserveReactor(_firstMessages, CancellationToken.None).Subscribe(_ => { }, error => _firstFailed.TrySetResult(error));
        _second = _channel.ObserveReactor(_secondMessages, CancellationToken.None).Subscribe(_ => { }, error => _secondFailed.TrySetResult(error));
        _firstMessages.OnNext(Register("first"));
        _secondMessages.OnNext(Register("second"));
        _callsBeforeOverflow = _calls.Count;

        _firstMessages.OnNext(new(new(new ReactorResult { DeliveryId = 1 })));
        _firstError = await _firstFailed.Task.WaitAsync(_deadline);
        _secondError = await _secondFailed.Task.WaitAsync(_deadline);

        _later = _channel.ObserveReactor(_laterMessages, CancellationToken.None).Subscribe(_ => { });
        _laterMessages.OnNext(Register("later"));
    }

    void Destroy()
    {
        _first?.Dispose();
        _second?.Dispose();
        _later?.Dispose();
        _firstMessages.Dispose();
        _secondMessages.Dispose();
        _laterMessages.Dispose();
    }

    [Fact] void should_fail_the_first_stream_as_exhausted() => ((RpcException)_firstError).StatusCode.ShouldEqual(StatusCode.ResourceExhausted);
    [Fact] void should_fail_the_second_stream_as_exhausted() => ((RpcException)_secondError).StatusCode.ShouldEqual(StatusCode.ResourceExhausted);
    [Fact] void should_open_a_fresh_call_on_the_next_observe() => (_callsBeforeOverflow, _calls.Count).ShouldEqual((1, 2));
}
