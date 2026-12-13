// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Observation;
using Grpc.Core;
using ProtoBuf.Grpc;
using ObserverService = Cratis.Chronicle.Contracts.Observation.IObservers;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Provides extension methods for waiting for projections to catch up without appending events first.
/// </summary>
public static class ProjectionCaughtUpExtensions
{
    /// <summary>
    /// Waits for a projection to catch up with the event types it handles as of the call.
    /// </summary>
    /// <param name="projection">The projection to wait for.</param>
    /// <param name="timeout">Server timeout, defaulting to 5 seconds. <see cref="TimeSpan.Zero"/> checks once and <see cref="Timeout.InfiniteTimeSpan"/> disables both deadlines. Otherwise, the client allows 200 extra milliseconds for the server to respond.</param>
    /// <returns>Whether the projection caught up, and any failures or outstanding projections reported by the kernel.</returns>
    /// <exception cref="KernelDoesNotSupportCaughtUpWait">The connected kernel does not support this wait.</exception>
    /// <exception cref="ProjectionCaughtUpWaitNotSupported">The handler or connection does not provide access to the kernel's observer service.</exception>
    public static Task<ProjectionCaughtUpResult> WaitTillCaughtUp(this IProjectionHandler projection, TimeSpan? timeout = default)
    {
        var handler = GetNativeHandler(projection);
        return WaitForSequence(handler, [handler.Id.Value], timeout);
    }

    /// <summary>
    /// Waits for a projection to catch up with the event types it handles as of the call.
    /// </summary>
    /// <typeparam name="TProjection">The type of projection to wait for.</typeparam>
    /// <param name="projections">The projection registry.</param>
    /// <param name="timeout">Server timeout, defaulting to 5 seconds. <see cref="TimeSpan.Zero"/> checks once and <see cref="Timeout.InfiniteTimeSpan"/> disables both deadlines. Otherwise, the client allows 200 extra milliseconds for the server to respond.</param>
    /// <returns>Whether the projection caught up, and any failures or outstanding projections reported by the kernel.</returns>
    /// <exception cref="KernelDoesNotSupportCaughtUpWait">The connected kernel does not support this wait.</exception>
    /// <exception cref="ProjectionCaughtUpWaitNotSupported">The handler or connection does not provide access to the kernel's observer service.</exception>
    public static Task<ProjectionCaughtUpResult> WaitTillCaughtUp<TProjection>(this IProjections projections, TimeSpan? timeout = default)
        where TProjection : IProjection => projections.GetHandlerFor<TProjection>().WaitTillCaughtUp(timeout);

    /// <summary>
    /// Waits for the requested projections to catch up with the event types they handle as of the call.
    /// </summary>
    /// <param name="projections">The projection registry.</param>
    /// <param name="projectionTypes">The projection types, or the read model types their projections maintain.</param>
    /// <param name="timeout">Server timeout, defaulting to 5 seconds. <see cref="TimeSpan.Zero"/> checks once and <see cref="Timeout.InfiniteTimeSpan"/> disables both deadlines. Otherwise, the client allows 200 extra milliseconds for the server to respond.</param>
    /// <returns>Whether every requested projection caught up, and any failures or outstanding projections reported by the kernel.</returns>
    /// <exception cref="KernelDoesNotSupportCaughtUpWait">The connected kernel does not support this wait.</exception>
    /// <exception cref="ProjectionCaughtUpWaitNotSupported">The registry or connection does not provide access to the kernel's observer service.</exception>
    /// <remarks>Each event sequence is checked separately. Projections on the same sequence share a snapshot.</remarks>
    public static async Task<ProjectionCaughtUpResult> WaitTillCaughtUp(this IProjections projections, IEnumerable<Type> projectionTypes, TimeSpan? timeout = default)
    {
        if (projections is not Projections registry)
        {
            throw new ProjectionCaughtUpWaitNotSupported(projections.GetType());
        }

        var groups = projectionTypes.Select(type => GetNativeHandler(registry.GetHandlerForProjectionOrReadModelType(type)))
            .GroupBy(handler => handler.EventSequenceId);
        var results = await Task.WhenAll(groups.Select(group => WaitForSequence(
            group.First(),
            group.Select(handler => handler.Id.Value).Distinct(StringComparer.Ordinal).ToArray(),
            timeout)));

        return new(
            results.All(result => result.IsCaughtUp),
            results.Any(result => result.TimedOut),
            results.SelectMany(result => result.FailedPartitions).ToArray(),
            results.SelectMany(result => result.OutstandingProjections).ToArray());
    }

    static ProjectionHandler GetNativeHandler(IProjectionHandler projection) =>
        projection is ProjectionHandler handler ? handler : throw new ProjectionCaughtUpWaitNotSupported(projection.GetType());

    static async Task<ProjectionCaughtUpResult> WaitForSequence(ProjectionHandler handler, IEnumerable<string> ids, TimeSpan? timeout)
    {
        var servicesAccessor = handler.ServicesAccessor ?? throw new ProjectionCaughtUpWaitNotSupported(handler.EventStore.Connection.GetType());
        var serverTimeout = timeout ?? TimeSpanFactory.DefaultTimeout();
        var isInfinite = serverTimeout == Timeout.InfiniteTimeSpan;
        using var cancellation = new CancellationTokenSource(isInfinite ? Timeout.InfiniteTimeSpan : serverTimeout + TimeSpan.FromMilliseconds(200));
        var request = new WaitForObserversCaughtUpRequest
        {
            EventStore = handler.EventStore.Name,
            Namespace = handler.EventStore.Namespace,
            EventSequenceId = handler.EventSequenceId,
            ObserverIds = ids,
            TimeoutMilliseconds = isInfinite ? 0 : Math.Max(1, (long)serverTimeout.TotalMilliseconds)
        };
        return await WaitForResponse(servicesAccessor.Services.Observers, request, cancellation.Token);
    }

    static async Task<ProjectionCaughtUpResult> WaitForResponse(ObserverService observers, WaitForObserversCaughtUpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await observers.WaitForCaughtUp(request, new CallContext(new CallOptions(cancellationToken: cancellationToken)));
            return new(response.IsSuccess, response.TimedOut, response.FailedPartitions.ToClient(), response.OutstandingObservers);
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Unimplemented)
        {
            throw new KernelDoesNotSupportCaughtUpWait(exception);
        }
        catch (RpcException exception) when (cancellationToken.IsCancellationRequested && exception.StatusCode is StatusCode.Cancelled or StatusCode.DeadlineExceeded)
        {
            return new(false, true, [], []);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(false, true, [], []);
        }
    }
}
