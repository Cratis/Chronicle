// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel;

public class when_its_lifetime_ends_while_a_call_is_starting : Specification
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    readonly IMultiplexedObservation _kernel = Substitute.For<IMultiplexedObservation>();
    readonly TaskCompletionSource<CancellationToken> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    CancellationToken _callToken;
    CancellationToken _lifetime;
    Exception _startingError;
    Exception _laterError;

    void Establish() => _kernel.Observe(Arg.Any<IObservable<MultiplexedClientMessage>>(), Arg.Any<CallContext>()).Returns(call =>
    {
        // Authentication can block the start synchronously while waiting for a token.
        var token = call.Arg<CallContext>().CancellationToken;
        _started.TrySetResult(token);
        if (!token.WaitHandle.WaitOne(TimeSpan.FromSeconds(10)))
        {
            throw new TimeoutException();
        }

        throw new OperationCanceledException(token);
    });

    async Task Because()
    {
        using var lifetime = new CancellationTokenSource();
        _lifetime = lifetime.Token;
        var channel = new MultiplexedObservationChannel(_kernel, NullLogger<MultiplexedObservationChannel>.Instance) { Lifetime = _lifetime };
        var starting = Task.Run(() => ObserveError(channel));
        _callToken = await _started.Task.WaitAsync(_deadline);
        await lifetime.CancelAsync();
        var later = Task.Run(() => ObserveError(channel));
        _startingError = await starting.WaitAsync(_deadline);
        _laterError = await later.WaitAsync(_deadline);
    }

    [Fact] void should_fail_the_starting_stream() => _startingError.ShouldBeOfExactType<OperationCanceledException>();
    [Fact] void should_refuse_the_later_stream_as_cancelled() => _laterError.ShouldBeOfExactType<OperationCanceledException>();
    [Fact] void should_refuse_the_later_stream_without_a_kernel_call() => _kernel.Received(1).Observe(Arg.Any<IObservable<MultiplexedClientMessage>>(), Arg.Any<CallContext>());
    [Fact] void should_have_handed_the_lifetime_to_the_kernel_call() => _callToken.ShouldEqual(_lifetime);

    static async Task<Exception> ObserveError(MultiplexedObservationChannel channel)
    {
        var error = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stream = channel.ObserveReactor(Observable.Never<ReactorMessage>(), CancellationToken.None)
            .Subscribe(_ => { }, failure => error.TrySetResult(failure));
        return await error.Task.WaitAsync(_deadline);
    }
}
