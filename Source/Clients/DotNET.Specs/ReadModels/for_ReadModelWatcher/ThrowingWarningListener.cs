// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Chronicle.ReadModels.for_ReadModelWatcher;

sealed class ThrowingWarningListener(string warning) : TraceListener
{
    readonly int _threadId = Environment.CurrentManagedThreadId;
    int _invocations;

    internal static int During(string warning, Action publish)
    {
        using var listener = new ThrowingWarningListener(warning);
        Trace.Listeners.Add(listener);
        try
        {
            publish();
            return listener._invocations;
        }
        finally
        {
            Trace.Listeners.Remove(listener);
        }
    }

    /// <inheritdoc/>
    public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message)
    {
        if (Environment.CurrentManagedThreadId == _threadId && eventType == TraceEventType.Warning && message == warning)
        {
            _invocations++;
            throw new WarningSinkFailed();
        }
    }

    /// <inheritdoc/>
    public override void Write(string? message)
    {
    }

    /// <inheritdoc/>
    public override void WriteLine(string? message)
    {
    }

    sealed class WarningSinkFailed() : Exception("The warning sink failed.");
}
