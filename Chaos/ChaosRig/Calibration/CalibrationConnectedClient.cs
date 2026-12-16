// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// The connection and silo reported by the server for an observer's client.
/// </summary>
/// <param name="ConnectionId">The client connection ID.</param>
/// <param name="SiloAddress">The Orleans parsable silo address.</param>
internal sealed record CalibrationConnectedClient(string ConnectionId, string SiloAddress);
