// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel.given;

public class a_channel_whose_first_kernel_call_fails_as_it_starts : Specification
{
    protected readonly InvalidOperationException _kernelError = new("token unavailable");
    protected readonly Subject<MultiplexedServerMessage> _server = new();
    protected readonly TaskCompletionSource<MultiplexedClientMessage> _write = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected MultiplexedObservationChannel _channel;
    protected int _calls;
    bool _throwOnObserve;
    IDisposable? _writesSubscription;

    void Establish()
    {
        var kernel = Substitute.For<IMultiplexedObservation>();
        kernel.Observe(Arg.Any<IObservable<MultiplexedClientMessage>>(), Arg.Any<CallContext>()).Returns(call =>
        {
            if (++_calls == 1)
            {
                return _throwOnObserve ? throw _kernelError : Observable.Throw<MultiplexedServerMessage>(_kernelError);
            }

            _writesSubscription = call.Arg<IObservable<MultiplexedClientMessage>>().Take(1).Subscribe(write => _write.TrySetResult(write));
            return _server;
        });
        _channel = new(kernel, NullLogger<MultiplexedObservationChannel>.Instance) { CoalesceDelay = TimeSpan.Zero };
    }

    protected void ThrowFromObserve() => _throwOnObserve = true;

    void Destroy()
    {
        _writesSubscription?.Dispose();
        _server.Dispose();
    }
}
