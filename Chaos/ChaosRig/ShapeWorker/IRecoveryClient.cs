// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>One process's observable stage and acknowledgement boundary.</summary>
internal interface IRecoveryClient
{
    /// <summary>Gets the namespaces owned by this process.</summary>
    IReadOnlyList<string> Namespaces { get; }

    /// <summary>Gets its current process and applied-session evidence.</summary>
    ShapeClientState State { get; }

    /// <summary>Appends a fresh marker, returning it only if acknowledged.</summary>
    /// <param name="namespace">The marker's namespace.</param>
    /// <param name="cancellation">The operation lifetime.</param>
    /// <returns>The acknowledged marker, if any.</returns>
    Task<ShapeMarker?> AppendMarker(string @namespace, CancellationToken cancellation);

    /// <summary>Checks the materialized value for an acknowledged marker.</summary>
    /// <param name="marker">The acknowledged marker.</param>
    /// <param name="cancellation">The operation lifetime.</param>
    /// <returns>Whether the marker's exact value is materialized.</returns>
    Task<bool> ReadMarker(ShapeMarker marker, CancellationToken cancellation);
}
