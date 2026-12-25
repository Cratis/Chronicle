// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// What <see cref="FederationPeerGate"/> decided about a call to the federation service.
/// </summary>
public enum FederationPeerGateDecision
{
    /// <summary>
    /// The caller is or was a peer of this kernel; the service decides whether it is admitted.
    /// </summary>
    Known = 0,

    /// <summary>
    /// The caller was never a peer of this kernel.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// The source address has made too many calls as an unknown peer and is refused without being looked at.
    /// </summary>
    Throttled = 2
}
