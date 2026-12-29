// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ExternalServices;

/// <summary>
/// Represents the part of an external service that describes how state is written to it: the permission and the named operations.
/// </summary>
/// <param name="AllowWrites">Whether sinks may write to the external service. Without it the service stays read only.</param>
/// <param name="Operations">The named operations that sinks refer to.</param>
public record ExternalServiceWrites(
    bool AllowWrites,
    IReadOnlyDictionary<string, ExternalServiceOperation> Operations)
{
    /// <summary>
    /// Gets the representation of a service that cannot be written to.
    /// </summary>
    public static readonly ExternalServiceWrites None = new(false, new Dictionary<string, ExternalServiceOperation>());
}
