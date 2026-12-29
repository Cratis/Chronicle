// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sinks;
using Grpc.Core;

namespace Cratis.Chronicle.Services;

/// <summary>
/// Builds gRPC failures that tell the caller when to retry.
/// </summary>
internal static class RetryLater
{
    /// <summary>
    /// Creates an unavailable response with a retry interval rounded up to whole seconds.
    /// </summary>
    /// <param name="message">The response detail.</param>
    /// <param name="retryAfter">The time to wait before retrying.</param>
    /// <returns>The gRPC exception to send to the caller.</returns>
    internal static RpcException Create(string message, TimeSpan retryAfter) => new(Unavailable(message), RetryAfter(retryAfter));

    /// <summary>
    /// Creates the retryable failure for a read interrupted by replay promotion.
    /// </summary>
    /// <returns>The gRPC exception to send to the caller.</returns>
    internal static RpcException ForPrimaryRead() => new PrimaryReadFailure(
        Unavailable("The read model is being replaced after a replay; retry the read."), RetryAfter(TimeSpan.FromSeconds(1)));

    /// <summary>
    /// Identifies a promotion failure already mapped by an in-process gRPC read.
    /// </summary>
    /// <param name="exception">The exception from the read.</param>
    /// <returns>Whether the exception already carries the retryable promotion response.</returns>
    internal static bool IsPrimaryReadFailure(Exception exception) => exception is PrimaryReadFailure;

    /// <summary>
    /// Runs a primary read and maps a replay promotion failure to a retryable gRPC response.
    /// </summary>
    /// <typeparam name="T">The type of result from the read.</typeparam>
    /// <param name="read">The read to run.</param>
    /// <returns>The result of the read.</returns>
    /// <exception cref="RpcException">Thrown when the read was interrupted by a replay promotion and can be retried.</exception>
    internal static async Task<T> ReadPrimary<T>(Func<Task<T>> read)
    {
        try
        {
            return await read();
        }
        catch (ReadModelPrimaryIsChanging)
        {
            throw ForPrimaryRead();
        }
    }

    static Status Unavailable(string message) => new(StatusCode.Unavailable, message);

    static Metadata RetryAfter(TimeSpan retryAfter) =>
        new() { { "retry-after", ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture) } };

    sealed class PrimaryReadFailure(Status status, Metadata trailers) : RpcException(status, trailers);
}
