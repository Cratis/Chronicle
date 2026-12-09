// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the claim an external authority puts only on access tokens it issues to an application itself
/// (for example with the client credentials grant), never on tokens issued on behalf of a user.
/// </summary>
public class ExternalApplicationClaim
{
    /// <summary>
    /// Gets the exact, case-sensitive claim type, for example "idtyp".
    /// </summary>
    public string? Type { get; init; }

    /// <summary>
    /// Gets the exact, case-sensitive claim value, for example "app".
    /// </summary>
    public string? Value { get; init; }
}
