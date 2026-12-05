// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Services;
using Grpc.AspNetCore.Server;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Records throttled diagnostics for gRPC authentication challenges.
/// </summary>
/// <param name="refusals">The process-wide throttle for refusal warnings.</param>
/// <param name="logger">The logger for diagnostics.</param>
internal sealed class AuthenticationRefusals(RefusalLogThrottle refusals, ILogger<AuthenticationRefusals> logger)
{
    /// <summary>
    /// Gets or sets the clock used by the refusal throttle.
    /// </summary>
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>
    /// Records a refusal for a gRPC endpoint if the throttle admits it.
    /// </summary>
    /// <param name="http">The challenged request, used only to get the endpoint metadata.</param>
    /// <param name="reason">The classified reason.</param>
    /// <param name="detail">A fixed OpenIddict error ID, exception type name, or the literal "none".</param>
    internal void Record(HttpContext http, AuthenticationRefusalReason reason, string detail)
    {
        try
        {
            var metadata = http.GetEndpoint()?.Metadata.GetMetadata<GrpcMethodMetadata>();
            if (metadata is null)
            {
                return;
            }

            var rpc = $"{metadata.Method.ServiceName}/{metadata.Method.Name}";
            if (refusals.ShouldLog($"auth|{rpc}|{reason}|{detail}", Clock.GetUtcNow(), out var suppressed))
            {
                logger.AuthenticationRefused(rpc, reason.ToLogValue(), detail, suppressed);
            }
        }
        catch
        {
            // A diagnostic must not prevent the handler from completing the challenge.
        }
    }
}
