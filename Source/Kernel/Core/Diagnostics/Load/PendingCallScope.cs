// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Chronicle.Diagnostics.Load;

/// <summary>
/// Lets a caller that gives up waiting for a grain call stop that call from counting as pending.
/// </summary>
/// <remarks>
/// A call stays in the <see cref="IKernelLoad"/> pending set until the grain call itself finishes. A subscriber
/// call can legitimately outlive the caller: the subscriber timeout elapses after seconds, while Orleans keeps the
/// call alive for its response timeout, up to an hour. Nothing is waiting on such a call any more, so it must not
/// make the kernel look overloaded. The caller opens a scope around the call; the outgoing grain call filter
/// registers what it started in the scope that is current; and the caller abandons the scope when it stops waiting.
/// </remarks>
public sealed class PendingCallScope : IDisposable
{
    static readonly AsyncLocal<PendingCallScope?> _current = new();

    readonly Lock _lock = new();
    readonly PendingCallScope? _previous;
    readonly GrainId? _target;
    readonly MethodInfo? _method;
    List<Action>? _releases = [];
    bool _disposed;

    PendingCallScope(PendingCallScope? previous, PendingCallSubject? subject, GrainId? target, MethodInfo? method)
    {
        _previous = previous;
        Subject = subject;
        _target = target;
        _method = method;
    }

    /// <summary>Gets the observer identity used to record the outcome of this delivery.</summary>
    internal PendingCallSubject? Subject { get; }

    /// <summary>
    /// Opens a scope that the current asynchronous flow, and the calls it makes, belong to until it is disposed.
    /// </summary>
    /// <returns>The <see cref="PendingCallScope"/>.</returns>
    public static PendingCallScope Begin() => Begin(null, null, null);

    /// <summary>
    /// Stops counting every call registered in this scope as pending. Safe to call more than once.
    /// </summary>
    public void Abandon()
    {
        List<Action>? releases;
        lock (_lock)
        {
            releases = _releases;
            _releases = null;
        }

        if (releases is null)
        {
            return;
        }

        foreach (var release in releases)
        {
            release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _current.Value = _previous;
    }

    /// <summary>Opens a scope whose subject applies only to the specified outgoing call.</summary>
    /// <param name="subject">The observer identity, if available.</param>
    /// <param name="target">The target grain, if the subscriber has a grain reference.</param>
    /// <param name="method">The grain interface method.</param>
    /// <returns>The scope.</returns>
    internal static PendingCallScope Begin(PendingCallSubject? subject, GrainId? target, MethodInfo? method)
    {
        var scope = new PendingCallScope(_current.Value, subject, target, method);
        _current.Value = scope;
        return scope;
    }

    /// <summary>Resolves the current subject only for its intended outgoing call.</summary>
    /// <param name="target">The outgoing grain id.</param>
    /// <param name="method">The outgoing interface method.</param>
    /// <returns>The matching subject, if any.</returns>
    internal static PendingCallSubject? SubjectFor(GrainId target, MethodInfo? method) =>
        _current.Value is { Subject: { } subject } scope && scope._target == target && scope._method == method ? subject : null;

    /// <summary>
    /// Registers how to stop counting a pending call with the current scope, if there is one.
    /// </summary>
    /// <param name="release">What to do when the caller abandons the call.</param>
    internal static void Register(Action release)
    {
        var scope = _current.Value;
        if (scope is null)
        {
            return;
        }

        lock (scope._lock)
        {
            if (scope._releases is null)
            {
                // Abandoned before the call was registered: the caller already stopped waiting.
                release();
                return;
            }

            scope._releases.Add(release);
        }
    }
}
