// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.ExternalServices;

/// <summary>
/// Represents what an HTTP operation sends as its request body.
/// </summary>
public enum ExternalServiceOperationBody
{
    /// <summary>
    /// The read model, as JSON.
    /// </summary>
    ReadModel = 0,

    /// <summary>
    /// No body.
    /// </summary>
    Empty = 1,

    /// <summary>
    /// A JSON Patch (RFC 6902) of what differs between the state read back from the service and the desired state.
    /// </summary>
    Patch = 2,

    /// <summary>
    /// A JSON Merge Patch (RFC 7386) of what differs between the state read back from the service and the desired state.
    /// </summary>
    MergePatch = 3
}
