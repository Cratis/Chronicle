// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Tracks release of an individual MongoDB database handle, independently of its client.
/// </summary>
/// <param name="databaseName">The name of the database opened by the handle.</param>
internal sealed class MongoDatabaseRelease(string databaseName)
{
    int _released;

    /// <summary>
    /// Gets whether the handle has been released.
    /// </summary>
    public bool IsReleased => Volatile.Read(ref _released) != 0;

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

    [MethodImpl(MethodImplOptions.NoInlining)]
    void ThrowReleased() => throw new ObjectDisposedException(databaseName, "The MongoDB database handle was released; open a new handle.");
}
