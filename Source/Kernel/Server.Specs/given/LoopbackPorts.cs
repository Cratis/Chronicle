// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;

namespace Cratis.Chronicle.Server.given;

/// <summary>
/// Hands out loopback ports for hosts that must know their port before they bind it, as Orleans does.
/// </summary>
/// <remarks>
/// A port the operating system picks can be handed to any other listener or connection between the probe and the bind.
/// These ports lie below the range the operating system picks from, and each one is handed out only once per process.
/// </remarks>
internal static class LoopbackPorts
{
    const int First = 20000;
    const int Count = 7000;
    static int _next = Random.Shared.Next(Count);

    /// <summary>
    /// Takes a loopback port that nothing listens on.
    /// </summary>
    /// <returns>The port.</returns>
    /// <exception cref="InvalidOperationException">Every port in the range is in use.</exception>
    internal static int Take()
    {
        for (var attempt = 0; attempt < Count; attempt++)
        {
            var port = First + (Interlocked.Increment(ref _next) % Count);
            try
            {
                using var listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
                return port;
            }
            catch (SocketException)
            {
                // Something outside this process uses the port: try the next one.
            }
        }

        throw new InvalidOperationException($"No free loopback port between {First} and {First + Count - 1}.");
    }
}
