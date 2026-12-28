// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Grpc.Core.Interceptors;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Cancels unary calls with a token, for contracts whose operations do not take a call context.
/// </summary>
/// <param name="cancellationToken">The token that cancels the calls.</param>
internal sealed class CallCancellationInterceptor(CancellationToken cancellationToken) : Interceptor
{
    /// <inheritdoc/>
    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        var existing = context.Options.CancellationToken;
        if (!existing.CanBeCanceled)
        {
            return continuation(request, new(context.Method, context.Host, context.Options.WithCancellationToken(cancellationToken)));
        }

        var linked = CancellationTokenSource.CreateLinkedTokenSource(existing, cancellationToken);
        try
        {
            var call = continuation(request, new(context.Method, context.Host, context.Options.WithCancellationToken(linked.Token)));
#pragma warning disable CA2025 // The linked source is meant to live until the response or the call's disposal, whichever is first.
            var response = DisposeWhenAnswered(call.ResponseAsync, linked);
#pragma warning restore CA2025
            return new(
                response,
                call.ResponseHeadersAsync,
                call.GetStatus,
                call.GetTrailers,
                () =>
                {
                    call.Dispose();
                    linked.Dispose();
                });
        }
        catch
        {
            linked.Dispose();
            throw;
        }
    }

    static async Task<TResponse> DisposeWhenAnswered<TResponse>(Task<TResponse> response, CancellationTokenSource linked)
    {
        using (linked)
        {
            return await response.ConfigureAwait(false);
        }
    }
}
