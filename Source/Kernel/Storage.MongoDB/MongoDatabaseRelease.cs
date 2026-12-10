// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Tracks release of an individual MongoDB database handle, independently of its client.
/// </summary>
internal sealed class MongoDatabaseRelease : IDisposable
{
    const long CountMask = 0xFFFF_FFFFL;
    const long ClosedBit = 1L << 32;
    const long GenerationMask = ~(CountMask | ClosedBit);
    const long GenerationUnit = 1L << 33;
    const long MaximumAdmitted = int.MaxValue;

    readonly CancellationTokenSource _lifetime = new();
    readonly Lock _transitions = new();
    readonly Action _exit;
    int _released;

    /// <summary>
    /// Admission in one word, so the count and the closed state change together: the low 32 bits count admitted
    /// operations, bit 32 is closed, and the bits above count how often admission has been reopened.
    /// </summary>
    long _state;
    Drain? _drain;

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
    internal int Admitted => (int)(Volatile.Read(ref _state) & CountMask);

    /// <summary>
    /// Gets the signal used to retire routes that depend on the handle.
    /// </summary>
    internal CancellationToken Lifetime { get; }

    /// <summary>
    /// Gets or sets a seam that runs between an exit's decrement and its drain decision, so specs can interleave deterministically.
    /// </summary>
    internal Action? AfterExitDecrement { get; set; }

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

        if ((Volatile.Read(ref _state) & ClosedBit) != 0)
        {
            ThrowUnavailable();
        }
    }

    /// <summary>
    /// Admits an operation. Dispose the returned scope when the operation, or the transaction it belongs to, has finished.
    /// </summary>
    /// <returns>The admission scope.</returns>
    public MongoAdmission Admit()
    {
        Enter();
        return new MongoAdmission(this);
    }

    /// <summary>
    /// Closes admission and returns a task that completes when every admitted operation has finished.
    /// </summary>
    /// <returns>The drain task.</returns>
    public Task Close()
    {
        lock (_transitions)
        {
            var state = Volatile.Read(ref _state);
            var drain = Volatile.Read(ref _drain);
            if (drain is null || drain.Generation != (state & GenerationMask))
            {
                drain = new(state & GenerationMask);
                Volatile.Write(ref _drain, drain);
            }

            if ((state & ClosedBit) == 0 && (Interlocked.Or(ref _state, ClosedBit) & CountMask) == 0)
            {
                drain.Completion.TrySetResult();
            }

            return drain.Completion.Task;
        }
    }

    /// <summary>
    /// Reopens admission after a removal was abandoned. A released handle stays closed.
    /// </summary>
    public void Reopen()
    {
        lock (_transitions)
        {
            if (IsReleased)
            {
                return;
            }

            // A new generation, so an exit of the abandoned drain can never complete a later close's drain.
            var state = Volatile.Read(ref _state);
            while ((state & ClosedBit) != 0)
            {
                var reopened = (state & CountMask) | (unchecked((state & GenerationMask) + GenerationUnit) & GenerationMask);
                var seen = Interlocked.CompareExchange(ref _state, reopened, state);
                if (seen == state)
                {
                    return;
                }

                state = seen;
            }
        }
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
        Enter();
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
        Enter();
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
        Enter();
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
        Enter();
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
        // Never decrements below zero, so a stray exit cannot borrow from the closed or generation bits.
        var state = Volatile.Read(ref _state);
        while (true)
        {
            if ((state & CountMask) == 0)
            {
                return;
            }

            var seen = Interlocked.CompareExchange(ref _state, state - 1, state);
            if (seen == state)
            {
                state--;
                break;
            }

            state = seen;
        }

        AfterExitDecrement?.Invoke();

        // Only the decrement that leaves the handle closed with nothing admitted drains it, decided from that one word.
        if ((state & (ClosedBit | CountMask)) == ClosedBit)
        {
            var drain = Volatile.Read(ref _drain);
            if (drain is not null && drain.Generation == (state & GenerationMask))
            {
                drain.Completion.TrySetResult();
            }
        }
    }

    /// <summary>
    /// Counts an operation in, refusing while released or closed and before the count could spill into the closed bit.
    /// </summary>
    void Enter()
    {
        if (IsReleased)
        {
            ThrowReleased();
        }

        // Never counts while closed, so a closed handle's count only falls and reaches zero exactly once.
        var state = Volatile.Read(ref _state);
        while (true)
        {
            if ((state & ClosedBit) != 0)
            {
                ThrowUnavailable();
            }

            if ((state & CountMask) == MaximumAdmitted)
            {
                ThrowTooManyAdmitted();
            }

            var seen = Interlocked.CompareExchange(ref _state, state + 1, state);
            if (seen == state)
            {
                return;
            }

            state = seen;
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
    void ThrowUnavailable()
    {
        if (IsReleased)
        {
            ThrowReleased();
        }

        ThrowClosed();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void ThrowClosed() => throw new ObjectDisposedException(DatabaseName, $"The MongoDB database '{DatabaseName}' is being removed; open a new handle after removal completes.");

    [MethodImpl(MethodImplOptions.NoInlining)]
    void ThrowReleased() => throw new ObjectDisposedException(DatabaseName, "The MongoDB database handle was released; open a new handle.");

    [MethodImpl(MethodImplOptions.NoInlining)]
    void ThrowTooManyAdmitted() => throw new InvalidOperationException($"The MongoDB database '{DatabaseName}' has too many operations admitted at once.");

    sealed class Drain(long generation)
    {
        public long Generation { get; } = generation;

        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
