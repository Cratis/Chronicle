// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The direction of an exchange over the dialer session to the authority.
/// </summary>
public enum FederationDialDirection
{
    /// <summary>
    /// The dialer pulls events from the authority.
    /// </summary>
    Pull = 0,

    /// <summary>
    /// The dialer serves events requested by the authority.
    /// </summary>
    Serve = 1
}
