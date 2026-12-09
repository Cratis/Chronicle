// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Connections;
using Grpc.Core;

namespace Cratis.Chronicle.Observation;

/// <summary>Releases the resources of a stream whose subscription could not open.</summary>
/// <param name="lease">The stream's start window.</param>
/// <param name="messages">The stream's outgoing messages.</param>
/// <param name="scheduler">The stream's delivery scheduler.</param>
internal sealed class ObserverSubscriptionStart(ObserverStartLease? lease, IDisposable messages, PartitionedDeliveryScheduler scheduler) : IDisposable
{
    readonly Lock _sync = new();
    Exception? _startError;
    bool _opened;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_opened)
        {
            scheduler.Stop();
            messages.Dispose();
            _ = scheduler.DrainAndDispose();
        }
    }

    /// <summary>Checks whether a failed open can be handed to reconnect supervision.</summary>
    /// <param name="exception">The failure while obtaining services or subscribing.</param>
    /// <returns>Whether the open failure is transient.</returns>
    internal static bool IsTransient(Exception exception) =>
        exception is RpcException || exception.ClassifyStreamError() == KernelConnectionErrorKind.ConnectionLost;

    /// <summary>Reports a connection-level failure delivered during subscription.</summary>
    /// <param name="connection">The connection that opened the stream.</param>
    /// <param name="connectionId">The connection id used by the registration.</param>
    /// <param name="exception">The stream error.</param>
    internal static void ReportConnectionFailure(IChronicleConnection connection, ConnectionId connectionId, Exception exception)
    {
        switch (exception.ClassifyStreamError())
        {
            case KernelConnectionErrorKind.SessionLost:
                connection.ReportSessionLost(connectionId);
                break;
            case KernelConnectionErrorKind.ConnectionRefused:
                connection.ReportRefusal(connectionId);
                break;
        }
    }

    /// <summary>Defers a failure that arrived during subscription to the start attempt.</summary>
    /// <param name="exception">The stream error.</param>
    /// <returns>Whether the start attempt will handle the error.</returns>
    internal bool DeferError(Exception exception)
    {
        lock (_sync)
        {
            if (_opened || lease is null)
            {
                return false;
            }

            _startError ??= exception;
            return true;
        }
    }

    /// <summary>Arms the settle window after the observation subscription is live.</summary>
    /// <param name="subscription">The subscription whose ownership passes to the observation.</param>
    internal void Opened(IDisposable subscription)
    {
        try
        {
            lock (_sync)
            {
                if (_startError is { } error)
                {
                    ExceptionDispatchInfo.Throw(error);
                }

                lease?.Opened();
                _opened = true;
            }
        }
        catch
        {
            subscription.Dispose();
            throw;
        }
    }
}
