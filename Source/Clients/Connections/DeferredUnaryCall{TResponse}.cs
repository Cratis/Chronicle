// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Owns a unary call whose continuation cannot run until authorization is ready.
/// </summary>
/// <typeparam name="TResponse">The RPC response.</typeparam>
sealed class DeferredUnaryCall<TResponse> : IDisposable
{
    readonly Lock _startGate = new();
    readonly CancellationTokenSource _disposal = new();
    AsyncUnaryCall<TResponse>? _call;
    Task<AsyncUnaryCall<TResponse>> _started = null!;

    /// <summary>
    /// Gets the signal that stops authorization when the outer call is disposed.
    /// </summary>
    internal CancellationToken DisposalToken => _disposal.Token;

    AsyncUnaryCall<TResponse> Call => Volatile.Read(ref _call) ?? throw new InvalidOperationException("The call has not started.");

    /// <inheritdoc/>
    public void Dispose()
    {
        AsyncUnaryCall<TResponse>? call;
        lock (_startGate)
        {
            if (_disposal.IsCancellationRequested)
            {
                return;
            }

            _disposal.Cancel();
            _disposal.Dispose();
            call = _call;
        }

        call?.Dispose();
    }

    /// <summary>
    /// Exposes the pending call through the gRPC unary call API.
    /// </summary>
    /// <param name="authorization">The authorization that must complete before starting the call.</param>
    /// <param name="start">Starts the call with the authorized context.</param>
    /// <typeparam name="TAuthorization">The type of context used to start the call.</typeparam>
    /// <returns>The unary call exposed to the caller.</returns>
    internal AsyncUnaryCall<TResponse> Wrap<TAuthorization>(Task<TAuthorization> authorization, Func<TAuthorization, AsyncUnaryCall<TResponse>> start)
    {
        _started = StartWhenAuthorized(authorization, start);
        return new AsyncUnaryCall<TResponse>(
            AwaitResponse(),
            static state => ((DeferredUnaryCall<TResponse>)state).AwaitHeaders(),
            static state => ((DeferredUnaryCall<TResponse>)state).Call.GetStatus(),
            static state => ((DeferredUnaryCall<TResponse>)state).Call.GetTrailers(),
            static state => ((DeferredUnaryCall<TResponse>)state).Dispose(),
            this);
    }

    async Task<AsyncUnaryCall<TResponse>> StartWhenAuthorized<TAuthorization>(Task<TAuthorization> authorization, Func<TAuthorization, AsyncUnaryCall<TResponse>> start)
    {
        var authorized = await authorization.ConfigureAwait(false);
        lock (_startGate)
        {
            if (_disposal.IsCancellationRequested)
            {
                throw new RpcException(new Status(StatusCode.Cancelled, string.Empty));
            }

            var call = start(authorized);
            Volatile.Write(ref _call, call);
            return call;
        }
    }

    async Task<TResponse> AwaitResponse()
    {
        var call = await _started.ConfigureAwait(false);
        return await call.ResponseAsync.ConfigureAwait(false);
    }

    async Task<Metadata> AwaitHeaders()
    {
        var call = await _started.ConfigureAwait(false);
        return await call.ResponseHeadersAsync.ConfigureAwait(false);
    }
}
