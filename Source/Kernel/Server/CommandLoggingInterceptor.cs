// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Services;
using Grpc.Core;
using Grpc.Core.Interceptors;

namespace Cratis.Chronicle.Server;

/// <summary>Supplies the server logger to unary command execution for the duration of a call.</summary>
/// <param name="logger">The logger for command failures.</param>
internal sealed class CommandLoggingInterceptor(ILogger<CommandLoggingInterceptor> logger) : Interceptor
{
    /// <inheritdoc/>
    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        using var logging = CommandExecutor.BeginLogging(logger);
        return await continuation(request, context);
    }
}
