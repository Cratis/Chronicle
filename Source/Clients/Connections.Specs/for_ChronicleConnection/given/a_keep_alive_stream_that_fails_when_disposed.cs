// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using Cratis.Chronicle.Contracts.Clients;
using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.given;

/// <summary>
/// A keep-alive stream that delivers one keep-alive and then stays open and silent. Disposing its subscription
/// ends the call with a cancellation first, the way disposing the channel ends an open call before the
/// subscription itself is disposed.
/// </summary>
public class a_keep_alive_stream_that_fails_when_disposed : IObservable<ConnectionKeepAlive>
{
    /// <summary>
    /// Gets how many times a subscription was disposed.
    /// </summary>
    public int Disposals { get; private set; }

    /// <inheritdoc/>
    public IDisposable Subscribe(IObserver<ConnectionKeepAlive> observer)
    {
        observer.OnNext(new ConnectionKeepAlive { ConnectionId = "connection" });
        return Disposable.Create(() =>
        {
            Disposals++;
            observer.OnError(new RpcException(new Status(StatusCode.Cancelled, "the channel was disposed")));
        });
    }
}
