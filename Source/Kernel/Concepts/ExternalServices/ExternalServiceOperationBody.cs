// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ExternalServices;

/// <summary>
/// Represents what an HTTP operation sends as its request body.
/// </summary>
public enum ExternalServiceOperationBody
{
    /// <summary>
    /// The read model, as JSON, in the shape the external service expects.
    /// </summary>
    ReadModel = 0,

    /// <summary>
    /// No body.
    /// </summary>
    None = 1
}
