// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Log messages for authentication refusals.
/// </summary>
internal static partial class AuthenticationRefusalsLogging
{
    /// <summary>
    /// Logs the reason authentication refused a gRPC call.
    /// </summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="rpc">The RPC name from the endpoint metadata.</param>
    /// <param name="reason">The fixed reason code.</param>
    /// <param name="detail">The fixed detail identifier.</param>
    /// <param name="suppressed">The number of refusals suppressed since the last entry.</param>
    [LoggerMessage(LogLevel.Warning, "Authentication refused the gRPC call {Rpc}: {Reason} ({Detail}; {Suppressed} refusals suppressed since the last entry)")]
    internal static partial void AuthenticationRefused(this ILogger<AuthenticationRefusals> logger, string rpc, string reason, string detail, int suppressed);
}
