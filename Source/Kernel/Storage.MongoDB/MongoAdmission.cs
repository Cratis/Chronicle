// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Keeps an operation or transaction admitted on a database handle until disposed, so a removal waits for it.
/// </summary>
/// <remarks>
/// Disposal ends the admission once, however often it is repeated and through whichever copy of the scope, so an
/// owner that disposes twice cannot end another operation's admission.
/// </remarks>
internal readonly struct MongoAdmission : IDisposable
{
    readonly Scope? _scope;

    /// <summary>
    /// Initializes a scope for an operation already admitted on the release state.
    /// </summary>
    /// <param name="release">The release state that admitted the operation.</param>
    internal MongoAdmission(MongoDatabaseRelease release) => _scope = new(release);

    /// <inheritdoc/>
    public void Dispose() => _scope?.Exit();

    sealed class Scope(MongoDatabaseRelease release)
    {
        int _exited;

        public void Exit()
        {
            if (Interlocked.Exchange(ref _exited, 1) == 0)
            {
                release.Exit();
            }
        }
    }
}
