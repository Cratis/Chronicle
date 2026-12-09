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
/// <remarks>
/// Streaming calls are long-lived and opened rarely. They and blocking unary calls still acquire tokens synchronously.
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
        if (context.Options.CancellationToken.IsCancellationRequested)
        {
            return DeferredUnaryCall<TResponse>.Failed(new Status(StatusCode.Cancelled, string.Empty));
        }

        var authorizedContext = context;
        CancellationTokenSource? providerCancellation = null;
        DeferredUnaryCall<TResponse>? deferred = null;
        try
        {
            providerCancellation = new CancellationTokenSource();
            var token = tokenProvider.GetAccessToken(providerCancellation.Token);
            if (!token.IsCompleted)
            {
                deferred = new DeferredUnaryCall<TResponse>();
                var authorization = AwaitAuthorization(token, providerCancellation, context, deferred.DisposalToken);
                providerCancellation = null; // The deferred wait owns the provider cancellation source now.

                // Capture only on the pending path, not for calls that already have a token.
                var (pendingRequest, pendingContext, start) = (request, context, continuation);
                var wrapped = deferred.Wrap(authorization, authorized =>
                {
                    ThrowIfCannotStart(pendingContext.Options);
                    return StartUnaryCall(pendingRequest, pendingContext, authorized, start);
                });
                deferred = null; // The returned call now owns disposal.
                return wrapped;
            }

            authorizedContext = AddAuthorization(context, token.IsCompletedSuccessfully ? token.Result : token.GetAwaiter().GetResult());
        }
        catch (Exception ex)
        {
            authorizedContext = WithoutToken(context, ex);
        }
        finally
        {
            providerCancellation?.Dispose();
            deferred?.Dispose();
        }

        return StartUnaryCall(request, context, authorizedContext, continuation);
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

    static void ThrowIfCannotStart(CallOptions options, CancellationToken disposalToken = default, CancellationToken deadlineToken = default)
    {
        if (disposalToken.IsCancellationRequested || options.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, string.Empty));
        }

        if (deadlineToken.IsCancellationRequested || (options.Deadline is { } deadline && DateTime.UtcNow >= deadline))
        {
            throw new RpcException(new Status(StatusCode.DeadlineExceeded, string.Empty));
        }
    }

    async Task<ClientInterceptorContext<TRequest, TResponse>> AwaitAuthorization<TRequest, TResponse>(
        Task<string?> tokenTask,
        CancellationTokenSource providerCancellation,
        ClientInterceptorContext<TRequest, TResponse> context,
        CancellationToken disposalToken)
        where TRequest : class
        where TResponse : class
    {
        var options = context.Options;

        // Use a separate signal so a provider timeout can fall back, but a deadline cannot start a call.
        var remaining = options.Deadline - DateTime.UtcNow;
        using var deadline = remaining is { } limit && limit <= tokenTimeout && limit.TotalMilliseconds < uint.MaxValue
            ? new CancellationTokenSource(limit > TimeSpan.Zero ? limit : TimeSpan.Zero)
            : null;
        var deadlineToken = deadline?.Token ?? default;
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(options.CancellationToken, disposalToken, deadlineToken);
        try
        {
            var token = await TokenRequests.WaitWithin(tokenTask, providerCancellation, tokenTimeout, wait.Token).ConfigureAwait(false);
            ThrowIfCannotStart(options, disposalToken, deadlineToken);
            return AddAuthorization(context, token);
        }
        catch (Exception ex)
        {
            ThrowIfCannotStart(options, disposalToken, deadlineToken);
            return WithoutToken(context, ex);
        }
    }

    AsyncUnaryCall<TResponse> StartUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        ClientInterceptorContext<TRequest, TResponse> authorizedContext,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
        where TRequest : class
        where TResponse : class
    {
        var call = continuation(request, authorizedContext);
        return new AsyncUnaryCall<TResponse>(
            HandleResponseAsync(call.ResponseAsync, request, context, continuation),
            call.ResponseHeadersAsync,
            call.GetStatus,
            call.GetTrailers,
            call.Dispose);
    }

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
                var contextWithRefreshedAuth = await AddAuthorizationAsync(context).ConfigureAwait(false);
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
        // Calls that still add headers synchronously must not invoke a pending provider on a single-threaded
        // scheduler or synchronization context that the provider needs in order to complete.
        return SynchronizationContext.Current is null && TaskScheduler.Current == TaskScheduler.Default
            ? TokenRequests.WaitWithin(operation, tokenTimeout, TimeProvider.System, cancellationToken)
            : TokenRequests.WaitWithin(token => Task.Run(() => operation(token), token), tokenTimeout, TimeProvider.System, cancellationToken);
    }

    ClientInterceptorContext<TRequest, TResponse> AddAuthorization<TRequest, TResponse>(ClientInterceptorContext<TRequest, TResponse> context)
        where TRequest : class
        where TResponse : class
    {
        var authorization = AddAuthorizationAsync(context);
        return authorization.IsCompletedSuccessfully ? authorization.Result : authorization.AsTask().GetAwaiter().GetResult();
    }

    async ValueTask<ClientInterceptorContext<TRequest, TResponse>> AddAuthorizationAsync<TRequest, TResponse>(ClientInterceptorContext<TRequest, TResponse> context)
        where TRequest : class
        where TResponse : class
    {
        try
        {
            var token = await RequestToken(tokenProvider.GetAccessToken, context.Options.CancellationToken).ConfigureAwait(false);
            return AddAuthorization(context, token);
        }
        catch (Exception ex)
        {
            return WithoutToken(context, ex);
        }
    }

    ClientInterceptorContext<TRequest, TResponse> AddAuthorization<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        string? token)
        where TRequest : class
        where TResponse : class
    {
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

    ClientInterceptorContext<TRequest, TResponse> WithoutToken<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        Exception exception)
        where TRequest : class
        where TResponse : class
    {
        if (exception is TimeoutException)
        {
            logger.TokenProviderTimedOut(context.Method.FullName, tokenTimeout.TotalSeconds);
        }
        else
        {
            logger.FailedToObtainToken(context.Method.FullName, TokenDiagnostics.Label(TokenDiagnostics.Categorize(exception)));
        }

        return context;
    }
}
