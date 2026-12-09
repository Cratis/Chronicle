// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// A unary gRPC call expired without a known outcome. The kernel may have committed a write even though no reply arrived.
/// </summary>
/// <param name="method">The full gRPC method name.</param>
/// <param name="deadline">The call's deadline, if set.</param>
/// <param name="inner">The gRPC deadline failure whose status and trailers are preserved.</param>
public class CallDeadlineExceeded(string method, DateTime? deadline, RpcException inner) : RpcException(
    inner.Status,
    inner.Trailers,
    $"The call '{method}' did not complete before its deadline ({deadline:O}). Its outcome is unknown: the kernel may still have carried it out, so a write may have committed. Read back or append with an idempotency key before retrying.")
{
    /// <summary>
    /// Gets the full gRPC method name.
    /// </summary>
    public string Method { get; } = method;

    /// <summary>
    /// Gets the call's deadline, if set.
    /// </summary>
    public DateTime? Deadline { get; } = deadline;
}
