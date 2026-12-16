// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// The evidence from a single reactor activity probe.
/// </summary>
/// <param name="Index">The reactor's index in the cohort.</param>
/// <param name="ExpectedEndpoint">The required silo endpoint, if the phase requires one.</param>
internal sealed record CalibrationReactorActivity(int Index, string? ExpectedEndpoint)
{
    /// <summary>Gets whether the client was connected at the end of the probe.</summary>
    public bool IsConnected { get; init; }

    /// <summary>Gets the client's connection ID at the end of the probe, if known.</summary>
    public string? ConnectionId { get; init; }

    /// <summary>Gets the connection ID on which the probe began, if a call was attempted.</summary>
    public string? ProbedConnectionId { get; init; }

    /// <summary>Gets the server's observer running state, if available.</summary>
    public ObserverRunningState? RunningState { get; init; }

    /// <summary>Gets whether the server reported a subscription, if available.</summary>
    public bool? IsSubscribed { get; init; }

    /// <summary>Gets the server's connected clients for the observer, if available.</summary>
    public IReadOnlyList<CalibrationConnectedClient>? ConnectedClients { get; init; }

    /// <summary>Gets the gRPC status or exception type of a failed call, if any.</summary>
    public string? ErrorStatus { get; init; }

    /// <summary>Gets the first line of the failed call's detail, if any.</summary>
    public string? ErrorDetail { get; init; }

    /// <summary>
    /// Gets the failed activity check, or no reason when this reactor is active.
    /// </summary>
    public string? Reason
    {
        get
        {
            if (ErrorStatus is not null) return "call-failed";
            if (!IsConnected) return "not-connected";
            if (RunningState is not ObserverRunningState.Active) return "observer-not-active";
            if (IsSubscribed is not true) return "not-subscribed";
            return SessionReason();
        }
    }

    /// <summary>Checks an Orleans parsable silo address against the required endpoint, ignoring its generation.</summary>
    /// <param name="address">The connected client's silo address.</param>
    /// <param name="endpoint">The required endpoint, or none to accept any silo.</param>
    /// <returns>Whether the address matches the endpoint requirement.</returns>
    internal static bool MatchesSilo(string address, string? endpoint) => endpoint is null || address.StartsWith($"{endpoint}@", StringComparison.Ordinal);

    string? SessionReason()
    {
        if (ConnectionId != ProbedConnectionId) return "session-not-in-connected-clients";
        var reason = "session-not-in-connected-clients";
        foreach (var client in ConnectedClients ?? [])
        {
            if (client.ConnectionId != ConnectionId) continue;
            if (MatchesSilo(client.SiloAddress, ExpectedEndpoint)) return null;
            reason = "silo-mismatch";
        }

        return reason;
    }
}
