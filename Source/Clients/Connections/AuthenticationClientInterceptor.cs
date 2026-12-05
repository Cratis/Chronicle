// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Represents an interceptor that adds authentication headers to gRPC calls.
/// </summary>
/// <param name="tokenProvider">The token provider for obtaining access tokens.</param>
/// <param name="logger">Logger for logging.</param>
/// <param name="tokenTimeout">How long a call waits for the token provider before it goes without a token.</param>
public class AuthenticationClientInterceptor(ITokenProvider tokenProvider, ILogger<AuthenticationClientInterceptor> logger, TimeSpan tokenTimeout) : Interceptor
{
    /// <summary>
    /// The metadata key for the authorization header.
    /// </summary>
    public const string AuthorizationMetadataKey = "authorization";

    /// <summary>
    /// How long a call waits for the token provider when no timeout is given.
    /// </summary>
    public static readonly TimeSpan DefaultTokenTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthenticationClientInterceptor"/> class.
    /// </summary>
    /// <param name="tokenProvider">The token provider for obtaining access tokens.</param>
    /// <param name="logger">Logger for logging.</param>
    public AuthenticationClientInterceptor(ITokenProvider tokenProvider, ILogger<AuthenticationClientInterceptor> logger)
        : this(tokenProvider, logger, DefaultTokenTimeout)
    {
    }

    /// <inheritdoc/>
    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        var call = continuation(request, AddAuthorization(context));

        return new AsyncUnaryCall<TResponse>(
            HandleResponseAsync(call.ResponseAsync, request, context, continuation),
            call.ResponseHeadersAsync,
            call.GetStatus,
            call.GetTrailers,
            call.Dispose);
    }

    /// <inheritdoc/>
    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncClientStreamingCallContinuation<TRequest, TResponse> continuation) =>
        continuation(AddAuthorization(context));

    /// <inheritdoc/>
    public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncServerStreamingCallContinuation<TRequest, TResponse> continuation) =>
        continuation(request, AddAuthorization(context));

    /// <inheritdoc/>
    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncDuplexStreamingCallContinuation<TRequest, TResponse> continuation) =>
        continuation(AddAuthorization(context));

    /// <inheritdoc/>
    public override TResponse BlockingUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        BlockingUnaryCallContinuation<TRequest, TResponse> continuation) =>
        continuation(request, AddAuthorization(context));

    async Task<TResponse> HandleResponseAsync<TRequest, TResponse>(
        Task<TResponse> responseTask,
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
        where TRequest : class
        where TResponse : class
    {
        try
        {
            return await responseTask.ConfigureAwait(false);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unauthenticated)
        {
            logger.AuthenticationFailedRetryingWithTokenRefresh(context.Method.FullName);

            if (!await TryRefreshToken(context.Method.FullName, context.Options.CancellationToken).ConfigureAwait(false))
            {
                // Do not replace the RPC's failure with an exception (possibly another RPC status) from the provider.
                throw;
            }

            try
            {
                // Built from the call as it was made, so the retry carries the refreshed token only.
                var contextWithRefreshedAuth = AddAuthorization(context);
                var retryCall = continuation(request, contextWithRefreshedAuth);

                logger.RetryingCallAfterTokenRefresh(context.Method.FullName);
                return await retryCall.ResponseAsync.ConfigureAwait(false);
            }
            catch (Exception retryEx)
            {
                logger.RetryAfterTokenRefreshFailed(context.Method.FullName, TokenDiagnostics.Label(TokenDiagnostics.Categorize(retryEx)));
                throw;
            }
        }
    }

    async Task<bool> TryRefreshToken(string method, CancellationToken cancellationToken)
    {
        try
        {
            await RequestToken(tokenProvider.Refresh, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.RetryAfterTokenRefreshFailed(method, TokenDiagnostics.Label(TokenDiagnostics.Categorize(ex)));
            return false;
        }
    }

    Task<string?> RequestToken(Func<CancellationToken, Task<string?>> operation, CancellationToken cancellationToken)
    {
        // Interceptors add headers synchronously. A provider invoked on a single-threaded scheduler or synchronization
        // context could otherwise post its continuation to the same thread that is waiting for it.
        return SynchronizationContext.Current is null && TaskScheduler.Current == TaskScheduler.Default
            ? TokenRequests.WaitWithin(operation, tokenTimeout, TimeProvider.System, cancellationToken)
            : TokenRequests.WaitWithin(token => Task.Run(() => operation(token), token), tokenTimeout, TimeProvider.System, cancellationToken);
    }

    ClientInterceptorContext<TRequest, TResponse> AddAuthorization<TRequest, TResponse>(ClientInterceptorContext<TRequest, TResponse> context)
        where TRequest : class
        where TResponse : class
    {
        try
        {
            var token = RequestToken(tokenProvider.GetAccessToken, context.Options.CancellationToken).GetAwaiter().GetResult();
            if (string.IsNullOrEmpty(token))
            {
                logger.NoTokenAvailable(context.Method.FullName);
                return context;
            }

            logger.AddingAuthenticationHeader(context.Method.FullName);

            var headers = new Metadata();
            if (context.Options.Headers is not null)
            {
                foreach (var entry in context.Options.Headers)
                {
                    if (entry.Key != AuthorizationMetadataKey)
                    {
                        headers.Add(entry);
                    }
                }
            }

            headers.Add(AuthorizationMetadataKey, $"Bearer {token}");

            return new ClientInterceptorContext<TRequest, TResponse>(
                context.Method,
                context.Host,
                context.Options.WithHeaders(headers));
        }
        catch (TimeoutException)
        {
            logger.TokenProviderTimedOut(context.Method.FullName, tokenTimeout.TotalSeconds);
            return context;
        }
        catch (Exception ex)
        {
            logger.FailedToObtainToken(context.Method.FullName, TokenDiagnostics.Label(TokenDiagnostics.Categorize(ex)));
            return context;
        }
    }
}
