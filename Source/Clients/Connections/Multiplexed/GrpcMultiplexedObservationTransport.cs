// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Grpc.Core;
using ProtoBuf.Grpc.Configuration;

namespace Cratis.Chronicle.Connections.Multiplexed;

/// <summary>
/// Drives the remote observation call directly so gRPC flow control reaches the channel's write queue.
/// </summary>
/// <param name="invoker">The connection's gRPC call invoker.</param>
/// <param name="configuration">The client factory's protobuf-net.Grpc binder and marshallers.</param>
internal sealed class GrpcMultiplexedObservationTransport(CallInvoker invoker, BinderConfiguration configuration) : IMultiplexedObservationTransport
{
    static readonly TimeSpan _requestDrainTimeout = TimeSpan.FromSeconds(1);
    readonly Method<MultiplexedClientMessage, MultiplexedServerMessage> _method = CreateMethod(configuration);

    /// <inheritdoc/>
    public Action<bool> Open(
        Func<CancellationToken, IAsyncEnumerable<MultiplexedClientMessage>> writes,
        Action<MultiplexedServerMessage> receive,
        Action<Exception?> end,
        CancellationToken lifetime)
    {
        var call = invoker.AsyncDuplexStreamingCall(_method, host: null, new CallOptions(cancellationToken: lifetime));
        var shutdown = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = Run();
        return drainRequests => shutdown.TrySetResult(drainRequests);

        async Task Run()
        {
            using var writing = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            var read = Read(call.ResponseStream, receive);
            var write = Write(call.RequestStream, writes(writing.Token), writing.Token);
            try
            {
                var finished = await Task.WhenAny(read, write, shutdown.Task).ConfigureAwait(false);
                if (finished == shutdown.Task)
                {
                    if (!await shutdown.Task.ConfigureAwait(false))
                    {
                        return;
                    }

                    // Give the final Close messages and the request half-close a chance to reach the kernel,
                    // but never keep the call alive indefinitely if it has stopped reading.
                    finished = await Task.WhenAny(read, write).WaitAsync(_requestDrainTimeout, lifetime).ConfigureAwait(false);
                }

                await finished.ConfigureAwait(false);
                end(null);
            }
            catch (Exception error)
            {
                end(error);
            }
            finally
            {
                call.Dispose();
                await writing.CancelAsync().ConfigureAwait(false);
                await Task.WhenAll(read, write).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

                // The call's outcome was already reported through end; mark the loops' faults as observed.
                _ = read.Exception;
                _ = write.Exception;
            }
        }
    }

    static Method<MultiplexedClientMessage, MultiplexedServerMessage> CreateMethod(BinderConfiguration configuration)
    {
        var contract = typeof(IMultiplexedObservation);
        var observe = contract.GetMethod(nameof(IMultiplexedObservation.Observe))!;
        var binder = configuration.Binder;
        var serviceName = binder.IsServiceContract(contract, out var service) ? service : null;
        var operationName = binder.IsOperationContract(observe, out var operation) ? operation : null;

        return new(
            MethodType.DuplexStreaming,
            serviceName ?? throw UnboundContract(),
            operationName ?? throw UnboundContract(),
            configuration.GetMarshaller<MultiplexedClientMessage>(),
            configuration.GetMarshaller<MultiplexedServerMessage>());
    }

    static RpcException UnboundContract() => new(new Status(StatusCode.Internal, "The multiplexed observation contract could not be bound."));

    static async Task Read(IAsyncStreamReader<MultiplexedServerMessage> responses, Action<MultiplexedServerMessage> receive)
    {
        while (await responses.MoveNext(CancellationToken.None).ConfigureAwait(false))
        {
            receive(responses.Current);
        }
    }

    static async Task Write(
        IClientStreamWriter<MultiplexedClientMessage> requests,
        IAsyncEnumerable<MultiplexedClientMessage> writes,
        CancellationToken cancellationToken)
    {
        // Await the actual gRPC write. The protobuf-net.Grpc observable bridge queues OnNext messages
        // in a second, unbounded buffer, preventing backpressure from reaching the caller's bounded queue.
        await foreach (var batch in writes.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await requests.WriteAsync(batch, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        await requests.CompleteAsync().ConfigureAwait(false);
    }
}
