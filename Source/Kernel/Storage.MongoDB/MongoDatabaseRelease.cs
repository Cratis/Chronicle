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
    readonly Action _exit;
    int _released;
    int _admitted;
    int _closed;
    TaskCompletionSource? _drained;

    /// <summary>
    /// Initializes the release state of a database handle.
    /// </summary>
    /// <param name="databaseName">The name of the database opened by the handle.</param>
    public MongoDatabaseRelease(string databaseName)
    {
        DatabaseName = databaseName;
        Lifetime = _lifetime.Token;
        _exit = Exit;
    }

    /// <summary>
    /// Gets whether the handle has been released.
    /// </summary>
    public bool IsReleased => Volatile.Read(ref _released) != 0;

    /// <summary>
    /// Gets the name of the database opened by the handle.
    /// </summary>
    internal string DatabaseName { get; }

    /// <summary>
    /// Gets the number of operations currently admitted on the handle.
    /// </summary>
    internal int Admitted => Volatile.Read(ref _admitted);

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

    /// <summary>
    /// Refuses operations after the handle has been released or while its database is being removed.
    /// </summary>
    public void ThrowIfUnavailable()
    {
        if (IsReleased)
        {
            ThrowReleased();
        }

        if (Volatile.Read(ref _closed) != 0)
        {
            ThrowClosed();
        }
    }

    /// <summary>
    /// Admits an operation. Dispose the returned scope when the operation, or the transaction it belongs to, has finished.
    /// </summary>
    /// <returns>The admission scope.</returns>
    public MongoAdmission Admit()
    {
        Interlocked.Increment(ref _admitted);
        if (IsReleased)
        {
            Exit();
            ThrowReleased();
        }

        if (Volatile.Read(ref _closed) != 0)
        {
            Exit();
            ThrowClosed();
        }

        return new MongoAdmission(this);
    }

    /// <summary>
    /// Closes admission and returns a task that completes when every admitted operation has finished.
    /// </summary>
    /// <returns>The drain task.</returns>
    public Task Close()
    {
        var drained = Volatile.Read(ref _drained);
        if (drained is null)
        {
            var created = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            drained = Interlocked.CompareExchange(ref _drained, created, null) ?? created;
        }

        Interlocked.Exchange(ref _closed, 1);
        if (Volatile.Read(ref _admitted) == 0)
        {
            drained.TrySetResult();
        }

        return drained.Task;
    }

    /// <summary>
    /// Reopens admission after a removal was abandoned.
    /// </summary>
    public void Reopen()
    {
        Volatile.Write(ref _closed, 0);
        Interlocked.Exchange(ref _drained, null);
    }

    /// <summary>
    /// Runs a synchronous operation that returns a value inside an admission scope.
    /// </summary>
    /// <typeparam name="TTarget">The type of the inner target.</typeparam>
    /// <typeparam name="TState">The type of the state passed to the operation.</typeparam>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="target">The inner target.</param>
    /// <param name="state">The state passed to the operation.</param>
    /// <param name="operation">The operation, preferably a static lambda.</param>
    /// <returns>The result of the operation.</returns>
    public TResult Run<TTarget, TState, TResult>(TTarget target, TState state, Func<TTarget, TState, TResult> operation)
    {
        Admit();
        try
        {
            return operation(target, state);
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>
    /// Runs a synchronous operation without a result inside an admission scope.
    /// </summary>
    /// <typeparam name="TTarget">The type of the inner target.</typeparam>
    /// <typeparam name="TState">The type of the state passed to the operation.</typeparam>
    /// <param name="target">The inner target.</param>
    /// <param name="state">The state passed to the operation.</param>
    /// <param name="operation">The operation, preferably a static lambda.</param>
    public void RunVoid<TTarget, TState>(TTarget target, TState state, Action<TTarget, TState> operation)
    {
        Admit();
        try
        {
            operation(target, state);
        }
        finally
        {
            Exit();
        }
    }

    /// <summary>
    /// Runs an asynchronous operation with a result, keeping it admitted until its task completes.
    /// </summary>
    /// <typeparam name="TTarget">The type of the inner target.</typeparam>
    /// <typeparam name="TState">The type of the state passed to the operation.</typeparam>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="target">The inner target.</param>
    /// <param name="state">The state passed to the operation.</param>
    /// <param name="operation">The operation, preferably a static lambda.</param>
    /// <returns>The operation's own task.</returns>
    public Task<TResult> RunAsync<TTarget, TState, TResult>(TTarget target, TState state, Func<TTarget, TState, Task<TResult>> operation)
    {
        Admit();
        Task<TResult> task;
        try
        {
            task = operation(target, state);
        }
        catch
        {
            Exit();
            throw;
        }

        ExitWhenCompleted(task);
        return task;
    }

    /// <summary>
    /// Runs an asynchronous operation without a result, keeping it admitted until its task completes.
    /// </summary>
    /// <typeparam name="TTarget">The type of the inner target.</typeparam>
    /// <typeparam name="TState">The type of the state passed to the operation.</typeparam>
    /// <param name="target">The inner target.</param>
    /// <param name="state">The state passed to the operation.</param>
    /// <param name="operation">The operation, preferably a static lambda.</param>
    /// <returns>The operation's own task.</returns>
    public Task RunTask<TTarget, TState>(TTarget target, TState state, Func<TTarget, TState, Task> operation)
    {
        Admit();
        Task task;
        try
        {
            task = operation(target, state);
        }
        catch
        {
            Exit();
            throw;
        }

        ExitWhenCompleted(task);
        return task;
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

    /// <summary>
    /// Ends one admission.
    /// </summary>
    internal void Exit()
    {
        if (Interlocked.Decrement(ref _admitted) == 0 && Volatile.Read(ref _closed) != 0)
        {
            Volatile.Read(ref _drained)?.TrySetResult();
        }
    }

    void ExitWhenCompleted(Task task)
    {
        if (task.IsCompleted)
        {
            Exit();
            return;
        }

        task.ConfigureAwait(false).GetAwaiter().UnsafeOnCompleted(_exit);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void ThrowClosed() => throw new ObjectDisposedException(DatabaseName, $"The MongoDB database '{DatabaseName}' is being removed; open a new handle after removal completes.");

    [MethodImpl(MethodImplOptions.NoInlining)]
    void ThrowReleased() => throw new ObjectDisposedException(DatabaseName, "The MongoDB database handle was released; open a new handle.");
}
