// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.ExternalServices;

/// <summary>
/// Represents the role an operation of an external service plays for a sink.
/// </summary>
public enum ExternalServiceOperationRole
{
    /// <summary>
    /// Creates or replaces the state of one instance.
    /// </summary>
    Upsert = 0,

    /// <summary>
    /// Removes one instance.
    /// </summary>
    Remove = 1,

    /// <summary>
    /// Reads the current state of one instance back.
    /// </summary>
    Read = 2
}
