// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Tracks release of an individual MongoDB database handle, independently of its client.
/// </summary>
internal sealed class MongoDatabaseRelease : IDisposable
{
    readonly CancellationTokenSource _lifetime = new();
    readonly string _databaseName;
    int _released;

    /// <summary>
    /// Initializes the release state of a database handle.
    /// </summary>
    /// <param name="databaseName">The name of the database opened by the handle.</param>
    public MongoDatabaseRelease(string databaseName)
    {
        _databaseName = databaseName;
        Lifetime = _lifetime.Token;
    }

    /// <summary>
    /// Gets whether the handle has been released.
    /// </summary>
    public bool IsReleased => Volatile.Read(ref _released) != 0;

    /// <summary>
    /// Gets the signal used to retire routes that depend on the handle.
    /// </summary>
    internal CancellationToken Lifetime { get; }

    /// <summary>
    /// Marks the handle as released.
    /// </summary>
    public void Release() => Volatile.Write(ref _released, 1);

    /// <summary>
    /// Refuses operations after the handle has been released.
    /// </summary>
    public void ThrowIfReleased()
    {
        if (IsReleased)
        {
            ThrowReleased();
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _lifetime.Dispose();

    /// <summary>
    /// Notifies route registrations after admission has closed.
    /// </summary>
    internal void NotifyReleased() => _lifetime.Cancel();

    /// <summary>
    /// Checks admission even before retirement notifications begin.
    /// </summary>
    /// <returns>True once release has started.</returns>
    internal bool HasStarted() => IsReleased;

    [MethodImpl(MethodImplOptions.NoInlining)]
    void ThrowReleased() => throw new ObjectDisposedException(_databaseName, "The MongoDB database handle was released; open a new handle.");
}
