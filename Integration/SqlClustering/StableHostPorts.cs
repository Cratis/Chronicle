// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;

namespace Cratis.Chronicle.Integration.SqlClustering;

/// <summary>
/// Allocates stable host ports outside the default Linux and macOS ephemeral ranges.
/// </summary>
internal static class StableHostPorts
{
    const int FirstPort = 20000;
    const int PortCount = 10000;

    static int _next = Random.Shared.Next(PortCount);

    /// <summary>
    /// Finds an available port while keeping parallel clusters in this process on separate ports.
    /// </summary>
    /// <returns>A port that was available at the time of the probe.</returns>
    /// <exception cref="SocketException">No available port was found or the probe failed.</exception>
    public static int Next()
    {
        for (var attempt = 0; attempt < PortCount; attempt++)
        {
            var port = FirstPort + (int)(unchecked((uint)Interlocked.Increment(ref _next)) % PortCount);
            using var listener = new TcpListener(IPAddress.Any, port);
            try
            {
                listener.Start();
                return port;
            }
            catch (SocketException exception) when (exception.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                // Another process owns this port; probe the next one.
            }
        }

        throw new SocketException((int)SocketError.AddressAlreadyInUse);
    }
}
