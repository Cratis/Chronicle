// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Kernel.Integration.for_DormantObserver.given;

/// <summary>
/// Records why calls to observers and calls that resume jobs failed, as their callers saw it.
/// </summary>
/// <remarks>
/// A grain that fails to activate never runs an incoming filter, so its failure is only visible to whoever called it.
/// </remarks>
public class FailedGrainCalls : IOutgoingGrainCallFilter
{
    readonly ConcurrentQueue<string> _failures = new();

    /// <summary>
    /// Gets the failures, in the order they were seen.
    /// </summary>
    public IReadOnlyList<string> All => [.. _failures];

    /// <inheritdoc/>
    public async Task Invoke(IOutgoingGrainCallContext context)
    {
        try
        {
            await context.Invoke();
        }
        catch (Exception ex) when (Record(context, ex))
        {
            throw;
        }
    }

    /// <summary>
    /// Forgets what was recorded.
    /// </summary>
    public void Reset() => _failures.Clear();

    bool Record(IOutgoingGrainCallContext context, Exception exception)
    {
        var target = context.TargetId.ToString();
        if (context.MethodName == nameof(IJob.Resume) || target.StartsWith("observer/", StringComparison.OrdinalIgnoreCase))
        {
            _failures.Enqueue($"{context.InterfaceName}.{context.MethodName} on {target}: {exception}");
        }

        return true;
    }
}
