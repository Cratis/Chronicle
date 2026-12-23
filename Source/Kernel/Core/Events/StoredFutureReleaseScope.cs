// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events;

/// <summary>Requests verified erasure reporting when releasing protected events for a durable future.</summary>
internal sealed class StoredFutureReleaseScope : IDisposable
{
    static readonly AsyncLocal<bool> _active = new();
    readonly bool _previous = _active.Value;

    /// <summary>Begins a release that must distinguish erasure from a failed read.</summary>
    internal StoredFutureReleaseScope() => _active.Value = true;

    /// <summary>Gets whether the caller requires verified erasure reporting.</summary>
    internal static bool IsActive => _active.Value;

    /// <inheritdoc/>
    public void Dispose() => _active.Value = _previous;
}
