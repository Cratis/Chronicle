// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents what the author of a write operation of an external service states about repeating it.
/// </summary>
/// <remarks>
/// This is a statement about the operation, not about the <c language="text">Idempotency-Key</c> header. The header is the mechanism Chronicle
/// sends with every write; stating an operation idempotent says the service honors it, or that the write is naturally repeatable.
/// </remarks>
[SuppressMessage("Design", "CA1008:Enums should have zero value", Justification = "There is deliberately no default: the author must state which of the two it is.")]
public enum ExternalServiceIdempotency
{
    /// <summary>
    /// Repeating the operation leaves the same result, so a replay can go through it.
    /// </summary>
    Idempotent = 1,

    /// <summary>
    /// Repeating the operation can change the result again, so a replay cannot go through it.
    /// </summary>
    NotIdempotent = 2
}
