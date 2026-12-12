// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents a cursor over the collections of a rehearsal or branch, listed in one batch.
/// </summary>
/// <typeparam name="T">The type of what is listed: names or collection documents.</typeparam>
/// <param name="names">The listed collections.</param>
internal sealed class BranchCollectionCursor<T>(IReadOnlyList<T> names) : IAsyncCursor<T>
{
    bool _moved;

    /// <inheritdoc/>
    public IEnumerable<T> Current => _moved ? names : throw new InvalidOperationException("The cursor has not been moved to its batch.");

    /// <inheritdoc/>
    public bool MoveNext(CancellationToken cancellationToken = default) => Advance(cancellationToken);

    /// <inheritdoc/>
    public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default) => Task.FromResult(Advance(cancellationToken));

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    bool Advance(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_moved)
        {
            return false;
        }

        _moved = true;
        return true;
    }
}
