// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Grpc.Core;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel.given;

public class a_scripted_grpc_observation_call : Specification
{
    protected static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    protected readonly InProcessAwareGrpcClientProxiesClientFactory _clientFactory = new();
    protected readonly CallInvoker _invoker = Substitute.For<CallInvoker>();
    protected readonly List<Method<MultiplexedClientMessage, MultiplexedServerMessage>> _methods = [];
    protected readonly TaskCompletionSource<MultiplexedClientMessage> _firstWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource<MultiplexedClientMessage> _secondWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource _finishFirstWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource<bool> _disposedAfterCompletingRequests = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource<bool> _deliverResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly IAsyncStreamReader<MultiplexedServerMessage> _responses = Substitute.For<IAsyncStreamReader<MultiplexedServerMessage>>();
    readonly TaskCompletionSource<bool> _finishReads = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _writeCount;
    int _readCount;
    bool _completedRequests;

    internal GrpcMultiplexedObservationTransport Transport => new(_invoker, _clientFactory.Configuration);

    void Establish()
    {
        var requests = Substitute.For<IClientStreamWriter<MultiplexedClientMessage>>();
        requests.WriteAsync(Arg.Any<MultiplexedClientMessage>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var message = call.Arg<MultiplexedClientMessage>();
            if (Interlocked.Increment(ref _writeCount) == 1)
            {
                _firstWrite.TrySetResult(message);
                return _finishFirstWrite.Task;
            }

            _secondWrite.TrySetResult(message);
            return Task.CompletedTask;
        });
        requests.CompleteAsync().Returns(_ =>
        {
            _completedRequests = true;
            return Task.CompletedTask;
        });
        _responses.MoveNext(Arg.Any<CancellationToken>()).Returns(_ =>
            Interlocked.Increment(ref _readCount) == 1 ? _deliverResponse.Task : _finishReads.Task);
        _invoker.AsyncDuplexStreamingCall(
                Arg.Any<Method<MultiplexedClientMessage, MultiplexedServerMessage>>(), Arg.Any<string>(), Arg.Any<CallOptions>())
            .Returns(call =>
            {
                _methods.Add(call.Arg<Method<MultiplexedClientMessage, MultiplexedServerMessage>>());
                return new AsyncDuplexStreamingCall<MultiplexedClientMessage, MultiplexedServerMessage>(
                    requests,
                    _responses,
                    Task.FromResult(new Metadata()),
                    () => Status.DefaultSuccess,
                    () => new Metadata(),
                    () =>
                    {
                        _finishFirstWrite.TrySetCanceled();
                        _deliverResponse.TrySetResult(false);
                        _finishReads.TrySetResult(false);
                        _disposedAfterCompletingRequests.TrySetResult(_completedRequests);
                    });
            });
    }
}
