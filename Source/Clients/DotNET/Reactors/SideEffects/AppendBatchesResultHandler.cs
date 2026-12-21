// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;

namespace Cratis.Chronicle.Reactors.SideEffects;

/// <summary>
/// Appends the batches a reactor returns in order, stopping at the first rejected batch.
/// </summary>
[Singleton]
public sealed class AppendBatchesResultHandler : IReactorSideEffectHandler
{
    /// <inheritdoc/>
    public bool CanHandle(ReactorContext reactorContext, object value) => value is AppendBatches;

    /// <inheritdoc/>
    public async Task<Result<ReactorSideEffectFailure>> Handle(ReactorContext reactorContext, IEventStore eventStore, object value)
    {
        var batches = ((AppendBatches)value).Batches;
        for (var batchIndex = 0; batchIndex < batches.Count; batchIndex++)
        {
            var batch = batches[batchIndex];
            if (batch.Count == 0)
            {
                reactorContext.AppendBatchCompleted?.Invoke(batchIndex, batch, null);
                continue;
            }

            var events = ReactorEffectKeys.Apply(reactorContext, eventStore, MixedSideEffectsResultHandler.ResolveEvents(reactorContext, batch), batchIndex);
            var result = await eventStore.EventLog.AppendMany(events);
            reactorContext.AppendBatchCompleted?.Invoke(batchIndex, batch, result);
            if (!result.IsSuccess)
            {
                return Result.Failed(ReactorSideEffectFailure.FromAppendResult(result, events.Select(@event => @event.EventSourceId), reactorContext));
            }
        }

        return Result.Success<ReactorSideEffectFailure>();
    }
}
