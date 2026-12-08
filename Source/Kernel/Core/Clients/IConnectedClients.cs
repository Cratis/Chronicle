// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Generations.Deployment;
using Orleans.CodeGeneration;

namespace Cratis.Chronicle.Clients;

/// <summary>
/// Defines a system for tracking the clients connected to a specific silo.
/// </summary>
/// <remarks>
/// The grain is keyed by the parsable string of the silo's <see cref="SiloAddress"/> and placed on
/// that silo, making the tracking local per silo. Use
/// <see cref="ConnectedClientsGrainFactoryExtensions.GetConnectedClients"/> to get the grain for a silo.
/// </remarks>
[Version(4)]
public interface IConnectedClients : IGrainWithStringKey
{
    /// <summary>
    /// Drop reservations that expired and disconnect clients that have not been seen within the stale threshold.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Run by the <see cref="Supervision.ISiloSupervisor"/> of the silo as the safety net for a client that vanished without
    /// its connection reporting it. A connection that closes is reported through <see cref="OnClientDisconnected"/> at once.
    /// </remarks>
    Task Revise();

    /// <summary>
    /// Report that a client was connected.
    /// </summary>
    /// <param name="connectionId">The connection identifier.</param>
    /// <param name="version">The version of the client.</param>
    /// <param name="isRunningWithDebugger">Whether or not the client is running with debugger.</param>
    /// <param name="processId">The identifier of the client process.</param>
    /// <param name="processPath">The full path of the client process executable.</param>
    /// <param name="machineName">The name of the machine the client process is running on.</param>
    /// <param name="clientType">The type of the client (for example, <c language="csharp">.NET</c>).</param>
    /// <returns>Awaitable task.</returns>
    Task OnClientConnected(ConnectionId connectionId, string version, bool isRunningWithDebugger, int processId, string processPath, string machineName, string clientType);

    /// <summary>
    /// Put back a client the registry lost while its connection stayed open and the client kept responding.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="OnClientConnected"/> this is not a new connection: it fulfils no reservation, and a client the
    /// registry already knows is left exactly as it is.
    /// </remarks>
    /// <param name="connectionId">The connection identifier.</param>
    /// <param name="version">The version of the client.</param>
    /// <param name="isRunningWithDebugger">Whether or not the client is running with debugger.</param>
    /// <param name="processId">The identifier of the client process.</param>
    /// <param name="processPath">The full path of the client process executable.</param>
    /// <param name="machineName">The name of the machine the client process is running on.</param>
    /// <param name="clientType">The type of the client (for example, <c language="csharp">.NET</c>).</param>
    /// <returns>Awaitable task.</returns>
    Task OnClientRestored(ConnectionId connectionId, string version, bool isRunningWithDebugger, int processId, string processPath, string machineName, string clientType);

    /// <summary>
    /// Report that a client was disconnected.
    /// </summary>
    /// <param name="connectionId">The connection identifier.</param>
    /// <param name="reason">Reason for disconnected.</param>
    /// <returns>Awaitable task.</returns>
    Task OnClientDisconnected(ConnectionId connectionId, string reason);

    /// <summary>
    /// Register that the client was seen.
    /// </summary>
    /// <param name="connectionId">The connection identifier.</param>
    /// <returns>True if connection is considered connected, false if not.</returns>
    Task<bool> OnClientPing(ConnectionId connectionId);

    /// <summary>
    /// Check whether or not a client by its <see cref="ConnectionId"/> is connected.
    /// </summary>
    /// <param name="connectionId">The <see cref="ConnectionId"/> to check.</param>
    /// <returns>True if connected, false if not.</returns>
    Task<bool> IsConnected(ConnectionId connectionId);

    /// <summary>
    /// Records projections declared by an existing connection. Unknown connections are ignored.
    /// </summary>
    /// <param name="connectionId">The declaring connection.</param>
    /// <param name="eventStore">The event store containing the projections.</param>
    /// <param name="projections">The declared projection identifiers.</param>
    /// <returns>Awaitable task.</returns>
    Task RecordDeclaredProjections(ConnectionId connectionId, EventStoreName eventStore, IEnumerable<ProjectionId> projections);

    /// <summary>
    /// Records that an observer accepted a subscription from an existing connection. Unknown connections are ignored.
    /// </summary>
    /// <param name="connectionId">The connection that subscribed the observer.</param>
    /// <param name="observer">The <see cref="ObserverKey"/> of the observer.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// When the connection is dropped, the observers recorded for it are told, so they can hand over to another client without
    /// waiting for the observer watchdog. The record is kept until then, even if the observer has since been unsubscribed,
    /// because telling an observer about a connection it does not know changes nothing.
    /// </remarks>
    Task RecordObserver(ConnectionId connectionId, ObserverKey observer);

    /// <summary>
    /// Gets whether this silo holds a live, authorized delivery stream for an observer and connection.
    /// </summary>
    /// <param name="connectionId">The connection the stream was registered for.</param>
    /// <param name="observer">The <see cref="ObserverKey"/> of the observer.</param>
    /// <param name="observerType">The <see cref="ObserverType"/> of the observer.</param>
    /// <returns>True when the stream is registered; otherwise false.</returns>
    /// <remarks>
    /// Answers from the delivery streams registered on the silo of this registry, whether or not this registry holds the connection.
    /// </remarks>
    Task<bool> HasObserverStream(ConnectionId connectionId, ObserverKey observer, ObserverType observerType);

    /// <summary>
    /// Records definition registration versions for projections declared by an existing connection.
    /// </summary>
    /// <param name="connectionId">The declaring connection.</param>
    /// <param name="eventStore">The event store containing the projections.</param>
    /// <param name="projections">The declared projection identifiers.</param>
    /// <param name="registeredVersion">The definition registration version, not the connected client's version.</param>
    /// <returns>Awaitable task.</returns>
    Task RecordDeclaredProjectionVersions(ConnectionId connectionId, EventStoreName eventStore, IEnumerable<ProjectionId> projections, string? registeredVersion);

    /// <summary>
    /// Gets registration evidence for every connected client declaring a projection, including legacy declarations without a version.
    /// </summary>
    /// <param name="eventStore">The projection's event store.</param>
    /// <param name="projection">The projection identifier.</param>
    /// <returns>A snapshot of declaring connections and their registration versions.</returns>
    Task<IEnumerable<ProjectionRegistration>> GetProjectionRegistrations(EventStoreName eventStore, ProjectionId projection);

    /// <summary>
    /// Checks whether a currently connected client declares a projection.
    /// </summary>
    /// <param name="eventStore">The projection's event store.</param>
    /// <param name="projection">The projection identifier.</param>
    /// <returns>Whether a connected client declares the projection.</returns>
    Task<bool> DeclaresProjection(EventStoreName eventStore, ProjectionId projection);

    /// <summary>
    /// Gets the <see cref="ConnectedClient"/> from the <see cref="ConnectionId"/>.
    /// </summary>
    /// <param name="connectionId"><see cref="ConnectionId"/> to get for.</param>
    /// <returns>The <see cref="ConnectedClient"/> associated with the <see cref="ConnectionId"/>.</returns>
    Task<ConnectedClient> GetConnectedClient(ConnectionId connectionId);

    /// <summary>
    /// Gets all the connected clients.
    /// </summary>
    /// <returns>A collection of <see cref="ConnectedClient"/>.</returns>
    Task<IEnumerable<ConnectedClient>> GetAllConnectedClients();

    /// <summary>
    /// Gets the number of clients connected to this silo, including short-lived reservations from
    /// <see cref="ReserveConnection"/>.
    /// </summary>
    /// <returns>The number of connected clients.</returns>
    Task<int> GetConnectionCount();

    /// <summary>
    /// Reserve a connection slot ahead of a client actually connecting.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A least-connections client asks every candidate silo for its count, picks the lowest, and
    /// reserves a slot there before starting the real (comparatively slow) connect handshake - so a
    /// second client probing concurrently sees this pick reflected immediately instead of racing on
    /// a stale count and colliding on the same silo. <see cref="OnClientConnected"/> clears the
    /// oldest outstanding reservation when the real connection registers, so a successful connect
    /// does not double-count. If the connection attempt never completes (the client crashes, or
    /// picks a different silo after all), the reservation is never explicitly released - it simply
    /// expires on its own shortly after.
    /// </remarks>
    Task ReserveConnection();
}
