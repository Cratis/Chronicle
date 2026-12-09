// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Keeps an operation or transaction admitted on a database handle until disposed, so a removal waits for it.
/// </summary>
/// <param name="release">The release state that admitted the scope, or null for a no-op scope.</param>
internal readonly struct MongoAdmission(MongoDatabaseRelease? release) : IDisposable
{
    /// <inheritdoc/>
    public void Dispose() => release?.Exit();
}
