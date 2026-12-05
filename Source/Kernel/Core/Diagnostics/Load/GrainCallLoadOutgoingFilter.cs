// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;

namespace Cratis.Chronicle.Diagnostics.Load;

/// <summary>
/// Counts the grain calls this silo has made that are still waiting for an answer.
/// </summary>
/// <param name="load">The <see cref="IKernelLoad"/> to report to.</param>
internal sealed class GrainCallLoadOutgoingFilter(IKernelLoad load) : IOutgoingGrainCallFilter
{
    static readonly ConcurrentDictionary<GrainType, string> _callerNames = new();

    /// <inheritdoc/>
    public async Task Invoke(IOutgoingGrainCallContext context)
    {
        var method = context.InterfaceMethod;
        var target = context.TargetId;
        var grainType = GrainTargets.GrainTypeOf(method);
        var call = load is IPendingCallTracker tracker
            ? BeginPending(tracker, context.SourceId, target, method, grainType)
            : load.BeginPending(grainType, GrainTargets.EventStoreOf(grainType, KeyOf(target)));
        PendingCallScope.Register(() => load.EndPending(call));
        try
        {
            await context.Invoke();
        }
        finally
        {
            load.EndPending(call);
        }
    }

    static PendingCall BeginPending(IPendingCallTracker tracker, GrainId? source, GrainId target, MethodInfo? method, string grainType)
    {
        var methodName = method?.Name ?? "unknown";
        var caller = source is { } callerId ? _callerNames.GetOrAdd(callerId.Type, static type => type.ToString()) : "service";
        return PendingCallScope.SubjectFor(target, method) is { } subject
            ? tracker.BeginPending(grainType, string.Empty, subject, methodName, caller)
            : tracker.BeginPending(grainType, GrainTargets.EventStoreOf(grainType, KeyOf(target)), methodName, caller);
    }

    static string KeyOf(GrainId target) => target.Key.ToString() ?? string.Empty;
}
