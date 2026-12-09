// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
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
    /// <remarks>Left unguarded so cleanup after a release can still tell whether a transaction needs aborting.</remarks>
    public bool IsInTransaction => inner.IsInTransaction;

    /// <inheritdoc/>
    public BsonTimestamp OperationTime => Guarded().OperationTime;

    /// <inheritdoc/>
    public ClientSessionOptions Options => Guarded().Options;

    /// <inheritdoc/>
    public IServerSession ServerSession => Guarded().ServerSession;

    /// <inheritdoc/>
    public ICoreSessionHandle WrappedCoreSession => Guarded().WrappedCoreSession;

    /// <inheritdoc/>
    /// <remarks>Left unguarded: aborting only discards work, and cleanup after a release must not replace the original error.</remarks>
    public void AbortTransaction(CancellationToken cancellationToken = default) => inner.AbortTransaction(cancellationToken);

    /// <inheritdoc/>
    /// <remarks>Left unguarded: aborting only discards work, and cleanup after a release must not replace the original error.</remarks>
    public Task AbortTransactionAsync(CancellationToken cancellationToken = default) => inner.AbortTransactionAsync(cancellationToken);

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
        var guarded = GuardCallback(callback);
        return release.Run(inner, (guarded, transactionOptions, cancellationToken), static (i, s) => i.WithTransaction(s.guarded, s.transactionOptions, s.cancellationToken));
    }

    /// <inheritdoc/>
    public Task<TResult> WithTransactionAsync<TResult>(Func<IClientSessionHandle, CancellationToken, Task<TResult>> callbackAsync, TransactionOptions? transactionOptions = null, CancellationToken cancellationToken = default)
    {
        var guarded = GuardCallback(callbackAsync);
        return release.RunAsync(inner, (guarded, transactionOptions, cancellationToken), static (i, s) => i.WithTransactionAsync(s.guarded, s.transactionOptions, s.cancellationToken));
    }

    /// <inheritdoc/>
    public void Dispose() => inner.Dispose();

    Func<IClientSessionHandle, CancellationToken, TResult> GuardCallback<TResult>(
        Func<IClientSessionHandle, CancellationToken, TResult> callback,
        [CallerArgumentExpression(nameof(callback))] string? parameter = null)
    {
        ArgumentNullException.ThrowIfNull(callback, parameter);
        return (_, token) =>
        {
            release.ThrowIfReleased();
            return callback(this, token);
        };
    }

    IClientSessionHandle Guarded()
    {
        release.ThrowIfReleased();
        return inner;
    }
}
