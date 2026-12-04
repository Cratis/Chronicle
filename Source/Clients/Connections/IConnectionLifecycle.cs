// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Defines a system for the lifecycle of the client.
/// </summary>
public interface IConnectionLifecycle
{
    /// <summary>
    /// Adds or removes event handlers for when the connection is connected.
    /// </summary>
    event Connected OnConnected;

    /// <summary>
    /// Adds or removes event handlers for when the connection is disconnected.
    /// </summary>
    event Disconnected OnDisconnected;

    /// <summary>
    /// Gets whether, or not the client is connected.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// Gets the current connection identifier.
    /// </summary>
    ConnectionId ConnectionId { get; }

    /// <summary>
    /// Called when the client gets connected to the kernel.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Connected();

    /// <summary>
    /// Called when the client is disconnected to the kernel.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Disconnected();

    /// <summary>
    /// Replaces the connection identifier, so the next handshake does not reuse one the kernel may still hold.
    /// </summary>
    /// <remarks>
    /// Called after a handshake that did not complete, while not connected. Does nothing unless implemented.
    /// </remarks>
    void RenewConnectionId()
    {
    }
}
