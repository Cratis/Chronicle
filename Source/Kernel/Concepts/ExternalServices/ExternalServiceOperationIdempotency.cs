// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ExternalServices;

/// <summary>
/// Represents what the author of an external service operation states about repeating it.
/// </summary>
public enum ExternalServiceOperationIdempotency
{
    /// <summary>
    /// Not stated. An HTTP operation follows its verb; a gRPC operation is not idempotent.
    /// </summary>
    Unspecified = 0,

    /// <summary>
    /// Repeating the operation leaves the same result: the service honors the idempotency key, or the write is naturally repeatable.
    /// </summary>
    Idempotent = 1,

    /// <summary>
    /// Repeating the operation can change the result again, such as creating another resource.
    /// </summary>
    NotIdempotent = 2
}
