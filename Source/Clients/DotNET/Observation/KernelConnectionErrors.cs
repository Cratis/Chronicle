// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Classifies errors raised while talking to the kernel, so transient connection loss and shutdown are not reported as failures.
/// </summary>
internal static class KernelConnectionErrors
{
    /// <summary>
    /// The refusal detail sent by deployed kernels.
    /// </summary>
    internal const string ConnectionRefusedDetail = "The connection is not available to the caller.";

    /// <summary>The status detail shared by legacy and enforced refusals.</summary>
    internal const string StoreAccessRefusedDetail = "Access to the System event store requires administrator privileges.";

    /// <summary>The gRPC trailer that distinguishes an enforced refusal.</summary>
    internal const string EntitlementRefusalTrailer = "chronicle-store-entitlement-refused";

    /// <summary>
    /// Classify an error that ended a kernel observation stream, looking through wrapping exceptions.
    /// </summary>
    /// <param name="exception">The <see cref="Exception"/> to classify.</param>
    /// <returns>The <see cref="KernelConnectionErrorKind"/> for the exception.</returns>
    /// <remarks>
    /// Any <see cref="OperationCanceledException"/> counts as cancellation, since the stream is only cancelled by the client itself.
    /// </remarks>
    internal static KernelConnectionErrorKind ClassifyStreamError(this Exception exception)
    {
        switch (exception)
        {
            case RpcException rpc:
                return ClassifyRpcError(rpc);

            case OperationCanceledException:
                return KernelConnectionErrorKind.Cancelled;

            case AggregateException aggregate when aggregate.InnerExceptions.Count > 0:
                return ClassifyAggregate(aggregate);
        }

        return exception.InnerException?.ClassifyStreamError() ?? KernelConnectionErrorKind.Failure;
    }

    /// <summary>
    /// Check whether an error thrown while handling an event was caused by the observer shutting down.
    /// </summary>
    /// <param name="exception">The <see cref="Exception"/> thrown while handling the event.</param>
    /// <param name="stoppingToken">The token that is cancelled when the observer stops.</param>
    /// <returns>True when the observer is stopping and the error is a cancellation or a lost kernel connection; false otherwise.</returns>
    /// <remarks>
    /// Only the stopping observer decides: handler code can make gRPC calls of its own, so a Cancelled or Unavailable status
    /// from a handler is a genuine failure unless the observer itself is stopping.
    /// </remarks>
    internal static bool IsInterruptedByShutdown(this Exception exception, CancellationToken stoppingToken) =>
        stoppingToken.IsCancellationRequested && !IsFailure(exception.ClassifyStreamError());

    static KernelConnectionErrorKind ClassifyRpcError(RpcException exception) => exception.StatusCode switch
    {
        StatusCode.Cancelled => KernelConnectionErrorKind.Cancelled,
        StatusCode.Unavailable => KernelConnectionErrorKind.ConnectionLost,
        StatusCode.PermissionDenied when string.Equals(exception.Status.Detail, ConnectionRefusedDetail, StringComparison.Ordinal) => KernelConnectionErrorKind.ConnectionRefused,
        StatusCode.PermissionDenied when IsStoreAccessRefusal(exception) => KernelConnectionErrorKind.StoreAccessRefused,
        _ when IsClientNotConnected(exception) => KernelConnectionErrorKind.SessionLost,
        _ => KernelConnectionErrorKind.Failure
    };

    static KernelConnectionErrorKind ClassifyAggregate(AggregateException exception)
    {
        var kinds = exception.InnerExceptions.Select(ClassifyStreamError).ToArray();
        if (kinds.All(kind => kind == KernelConnectionErrorKind.ConnectionRefused)) return KernelConnectionErrorKind.ConnectionRefused;
        if (kinds.All(kind => kind == KernelConnectionErrorKind.StoreAccessRefused)) return KernelConnectionErrorKind.StoreAccessRefused;
        if (kinds.Any(IsFailure)) return KernelConnectionErrorKind.Failure;
        if (kinds.Contains(KernelConnectionErrorKind.SessionLost)) return KernelConnectionErrorKind.SessionLost;
        return kinds.Contains(KernelConnectionErrorKind.ConnectionLost)
            ? KernelConnectionErrorKind.ConnectionLost
            : KernelConnectionErrorKind.Cancelled;
    }

    static bool IsFailure(KernelConnectionErrorKind kind) =>
        kind is KernelConnectionErrorKind.Failure or KernelConnectionErrorKind.ConnectionRefused or KernelConnectionErrorKind.StoreAccessRefused;

    static bool IsStoreAccessRefusal(RpcException exception) =>
        exception.Status.Detail == StoreAccessRefusedDetail && exception.Trailers.GetValue(EntitlementRefusalTrailer) == "true";

    static bool IsClientNotConnected(RpcException exception) =>
        exception.Status.Detail.Contains("ClientIsNotConnected", StringComparison.Ordinal)
        || exception.Message.Contains("ClientIsNotConnected", StringComparison.Ordinal);
}
