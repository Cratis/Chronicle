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
/// <param name="tokenTimeout">How long a call waits for the token provider before it fails.</param>
/// <remarks>
/// The token is attached through gRPC call credentials, which the channel reads asynchronously while it starts the
/// call. No thread waits for the token provider. A channel without TLS only reads call credentials when it is created
/// with the UnsafeUseInsecureChannelCallCredentials channel option.
/// </remarks>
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
        var contextWithAuth = AddAuthorization(context);
        var call = continuation(request, contextWithAuth);

        return new AsyncUnaryCall<TResponse>(
            HandleResponseAsync(call.ResponseAsync, request, contextWithAuth, continuation),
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
            return await responseTask;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unauthenticated)
        {
            logger.AuthenticationFailedRetryingWithTokenRefresh(context.Method.FullName);

            try
            {
                await BoundByTokenTimeout(tokenProvider.Refresh, context.Method.FullName, context.Options.CancellationToken);

                // The call credentials already on the context read the refreshed token when the retry starts.
                var retryCall = continuation(request, context);

                logger.RetryingCallAfterTokenRefresh(context.Method.FullName);
                return await retryCall.ResponseAsync;
            }
            catch (Exception retryEx)
            {
                logger.RetryAfterTokenRefreshFailed(context.Method.FullName, TokenDiagnostics.Label(TokenDiagnostics.Categorize(retryEx)));
                throw;
            }
        }
    }

    /// <summary>
    /// Attaches call credentials that read the access token while the call starts, without blocking a thread.
    /// </summary>
    /// <typeparam name="TRequest">The type of request.</typeparam>
    /// <typeparam name="TResponse">The type of response.</typeparam>
    /// <param name="context">The context of the call.</param>
    /// <returns>The context carrying the call credentials.</returns>
    ClientInterceptorContext<TRequest, TResponse> AddAuthorization<TRequest, TResponse>(ClientInterceptorContext<TRequest, TResponse> context)
        where TRequest : class
        where TResponse : class
    {
        var method = context.Method.FullName;
        var authorization = CallCredentials.FromInterceptor((authContext, metadata) => AddAuthorizationHeader(method, metadata, authContext.CancellationToken));
        var credentials = context.Options.Credentials is { } existing ? CallCredentials.Compose(existing, authorization) : authorization;

        return new ClientInterceptorContext<TRequest, TResponse>(
            context.Method,
            context.Host,
            context.Options.WithCredentials(credentials));
    }

    async Task AddAuthorizationHeader(string method, Metadata metadata, CancellationToken cancellationToken)
    {
        string? token;
        try
        {
            token = await BoundByTokenTimeout(tokenProvider.GetAccessToken, method, cancellationToken);
        }
        catch (Exception ex) when (ex is not RpcException && !cancellationToken.IsCancellationRequested)
        {
            logger.FailedToObtainToken(method, TokenDiagnostics.Label(TokenDiagnostics.Categorize(ex)));
            return;
        }

        if (string.IsNullOrEmpty(token))
        {
            logger.NoTokenAvailable(method);
            return;
        }

        logger.AddingAuthenticationHeader(method);
        metadata.Add(AuthorizationMetadataKey, $"Bearer {token}");
    }

    /// <summary>
    /// Waits for the token provider for no longer than the token timeout.
    /// </summary>
    /// <param name="operation">The operation on the token provider.</param>
    /// <param name="method">The gRPC method the token is for.</param>
    /// <param name="cancellationToken">Cancellation token of the call.</param>
    /// <returns>The token.</returns>
    /// <exception cref="RpcException">Thrown with <see cref="StatusCode.DeadlineExceeded"/> when the token provider did not answer in time.</exception>
    /// <remarks>
    /// The token provider is asked to stop when the time is up, and is abandoned if it does not. A token that is
    /// already there costs no timer.
    /// </remarks>
    async Task<string?> BoundByTokenTimeout(Func<CancellationToken, Task<string?>> operation, string method, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var fetching = operation(timeout.Token);
        if (fetching.IsCompleted)
        {
            return await fetching;
        }

        timeout.CancelAfter(tokenTimeout);
        try
        {
            return await fetching.WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            // Abandoned, not awaited: whatever it ends with later is observed here so it never surfaces as unobserved.
            _ = fetching.ContinueWith(static abandoned => _ = abandoned.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            logger.TokenProviderTimedOut(method, tokenTimeout.TotalSeconds);
            throw new RpcException(new Status(StatusCode.DeadlineExceeded, $"The token provider did not answer within {tokenTimeout.TotalSeconds} seconds"));
        }
    }
}
