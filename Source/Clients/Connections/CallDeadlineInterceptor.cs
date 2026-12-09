// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Grpc.Core.Interceptors;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Applies the default unary deadline and translates an expired unary call into an unknown-outcome failure.
/// </summary>
/// <param name="defaultDeadline">The deadline relative to the start of a unary call without an explicit deadline.</param>
/// <param name="timeProvider">The clock used to turn the default into an absolute deadline.</param>
internal sealed class CallDeadlineInterceptor(TimeSpan defaultDeadline, TimeProvider timeProvider) : Interceptor
{
    /// <summary>
    /// The default budget for unary calls.
    /// </summary>
    internal static readonly TimeSpan DefaultDeadline = TimeSpan.FromMinutes(1);

    /// <inheritdoc/>
    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        context = ApplyDefault(context);
        var method = context.Method.FullName;
        var deadline = context.Options.Deadline;
        try
        {
            var call = continuation(request, context);
            return new(ObserveResponse(call.ResponseAsync, method, deadline), call.ResponseHeadersAsync, call.GetStatus, call.GetTrailers, call.Dispose);
        }
        catch (RpcException error) when (error.StatusCode == StatusCode.DeadlineExceeded)
        {
            throw new CallDeadlineExceeded(method, deadline, error);
        }
    }

    /// <inheritdoc/>
    public override TResponse BlockingUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        BlockingUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        context = ApplyDefault(context);
        try
        {
            return continuation(request, context);
        }
        catch (RpcException error) when (error.StatusCode == StatusCode.DeadlineExceeded)
        {
            throw new CallDeadlineExceeded(context.Method.FullName, context.Options.Deadline, error);
        }
    }

    /// <summary>
    /// Checks whether a default deadline is positive or disables the default.
    /// </summary>
    /// <param name="deadline">The configured default deadline.</param>
    /// <returns>Whether the configured deadline can be used.</returns>
    internal static bool IsValid(TimeSpan deadline) => deadline > TimeSpan.Zero || deadline == Timeout.InfiniteTimeSpan;

    /// <summary>
    /// Rejects a default deadline that is neither positive nor infinite.
    /// </summary>
    /// <param name="deadline">The configured default deadline.</param>
    /// <exception cref="ArgumentOutOfRangeException">The deadline is neither positive nor infinite.</exception>
    internal static void EnsureValid(TimeSpan deadline)
    {
        if (!IsValid(deadline))
        {
            throw new ArgumentOutOfRangeException(nameof(deadline), deadline, "The default call deadline must be positive or Timeout.InfiniteTimeSpan.");
        }
    }

    static async Task<TResponse> ObserveResponse<TResponse>(Task<TResponse> response, string method, DateTime? deadline)
    {
        try
        {
            return await response.ConfigureAwait(false);
        }
        catch (RpcException error) when (error.StatusCode == StatusCode.DeadlineExceeded)
        {
            throw new CallDeadlineExceeded(method, deadline, error);
        }
    }

    ClientInterceptorContext<TRequest, TResponse> ApplyDefault<TRequest, TResponse>(ClientInterceptorContext<TRequest, TResponse> context)
        where TRequest : class
        where TResponse : class
    {
        if (context.Options.Deadline is not null || defaultDeadline == Timeout.InfiniteTimeSpan || LongRunningCalls.MethodNames.Contains(context.Method.FullName))
        {
            return context;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        return defaultDeadline > DateTime.MaxValue - now
            ? context
            : new(context.Method, context.Host, context.Options.WithDeadline(now + defaultDeadline));
    }
}
