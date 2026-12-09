// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Bindings;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Owns a driver session without giving callers access to its native client.
/// </summary>
/// <param name="inner">The native session.</param>
/// <param name="client">The guarded client that opened the session.</param>
/// <param name="release">The release state of the originating database handle.</param>
internal sealed class ReleasableMongoSession(IClientSessionHandle inner, ReleasableMongoClient client, MongoDatabaseRelease release) : IClientSessionHandle
{
    /// <inheritdoc/>
    public IMongoClient Client
    {
        get
        {
            release.ThrowIfReleased();
            return client;
        }
    }

    /// <inheritdoc/>
    public BsonDocument ClusterTime => Guarded().ClusterTime;

    /// <inheritdoc/>
    public bool IsImplicit => Guarded().IsImplicit;

    /// <inheritdoc/>
    public bool IsInTransaction => Guarded().IsInTransaction;

    /// <inheritdoc/>
    public BsonTimestamp OperationTime => Guarded().OperationTime;

    /// <inheritdoc/>
    public ClientSessionOptions Options => Guarded().Options;

    /// <inheritdoc/>
    public IServerSession ServerSession => Guarded().ServerSession;

    /// <inheritdoc/>
    public ICoreSessionHandle WrappedCoreSession => Guarded().WrappedCoreSession;

    /// <inheritdoc/>
    public void AbortTransaction(CancellationToken cancellationToken = default) => Guarded().AbortTransaction(cancellationToken);

    /// <inheritdoc/>
    public Task AbortTransactionAsync(CancellationToken cancellationToken = default) => Guarded().AbortTransactionAsync(cancellationToken);

    /// <inheritdoc/>
    public void AdvanceClusterTime(BsonDocument newClusterTime) => Guarded().AdvanceClusterTime(newClusterTime);

    /// <inheritdoc/>
    public void AdvanceOperationTime(BsonTimestamp newOperationTime) => Guarded().AdvanceOperationTime(newOperationTime);

    /// <inheritdoc/>
    public void CommitTransaction(CancellationToken cancellationToken = default) => Guarded().CommitTransaction(cancellationToken);

    /// <inheritdoc/>
    public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Guarded().CommitTransactionAsync(cancellationToken);

    /// <inheritdoc/>
    public void StartTransaction(TransactionOptions? transactionOptions = null) => Guarded().StartTransaction(transactionOptions);

    /// <inheritdoc/>
    public IClientSessionHandle Fork() => new ReleasableMongoSession(Guarded().Fork(), client, release);

    /// <inheritdoc/>
    public TResult WithTransaction<TResult>(Func<IClientSessionHandle, CancellationToken, TResult> callback, TransactionOptions? transactionOptions = null, CancellationToken cancellationToken = default)
    {
        var session = Guarded();
        ArgumentNullException.ThrowIfNull(callback);
        return session.WithTransaction(
            (_, token) =>
            {
                release.ThrowIfReleased();
                return callback(this, token);
            },
            transactionOptions,
            cancellationToken);
    }

    /// <inheritdoc/>
    public Task<TResult> WithTransactionAsync<TResult>(Func<IClientSessionHandle, CancellationToken, Task<TResult>> callbackAsync, TransactionOptions? transactionOptions = null, CancellationToken cancellationToken = default)
    {
        var session = Guarded();
        ArgumentNullException.ThrowIfNull(callbackAsync);
        return session.WithTransactionAsync(
            (_, token) =>
            {
                release.ThrowIfReleased();
                return callbackAsync(this, token);
            },
            transactionOptions,
            cancellationToken);
    }

    /// <inheritdoc/>
    public void Dispose() => inner.Dispose();

    IClientSessionHandle Guarded()
    {
        release.ThrowIfReleased();
        return inner;
    }
}
