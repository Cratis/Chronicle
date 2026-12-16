// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;

namespace Cratis.Chronicle.Diagnostics.Load;

/// <summary>
/// Counts the calls running on the grains of this silo and exposes the calling grain type to storage diagnostics.
/// </summary>
/// <param name="load">The <see cref="IKernelLoad"/> to report to.</param>
internal sealed class GrainCallLoadIncomingFilter(IKernelLoad load) : IIncomingGrainCallFilter
{
    static readonly ConcurrentDictionary<Type, string> _grainTypes = new();

    /// <inheritdoc/>
    public async Task Invoke(IIncomingGrainCallContext context)
    {
        var method = context.InterfaceMethod;
        var grainType = method?.DeclaringType is { } grainInterface
            ? _grainTypes.GetOrAdd(grainInterface, static (_, interfaceMethod) => GrainTargets.GrainTypeOf(interfaceMethod), method)
            : GrainTargets.GrainTypeOf(method);
        var eventStore = GrainTargets.EventStoreOf(grainType, context.TargetId.Key.ToString() ?? string.Empty);
        load.BeginRunning(grainType, eventStore);
        using var caller = CallingGrain.Enter(grainType);
        try
        {
            await context.Invoke();
        }
        finally
        {
            load.EndRunning(grainType, eventStore);
        }
    }
}
