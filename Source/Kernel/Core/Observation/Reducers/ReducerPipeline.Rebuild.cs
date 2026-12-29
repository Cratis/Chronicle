// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers;

/// <content>
/// Partial for rebuilding the read model of one partition away from the stored one.
/// </content>
public partial class ReducerPipeline
{
    /// <inheritdoc/>
    public IReducerPipeline OnSink(ISink sink) =>
        new ReducerPipeline(
            ReadModel,
            sink,
            objectComparer,
            readModelsCompliance,
            eventStore,
            eventStoreNamespace,
            ensureProvenance,
            guardWritesOnWatermark: false,
            _expandoObjectConverter,
            memoryGate);

    /// <inheritdoc/>
    public async Task<ReducerReplaceOutcome> Replace(ReducerContext context, ExpandoObject? state, EventSequenceNumber bound, bool createNotification = true)
    {
        await EnsureProvenance();

        // Only read to tell watchers whether the read model was added, modified or removed.
        var replaced = createNotification ? await Sink.FindInPrimaryOrDefault(context.Key) : null;
        var result = await Sink.ReplaceIsolated(context.Key, state, bound);
        var changed = result != IsolatedReplaceResult.Superseded && (state is not null || replaced is not null);
        return new(result, createNotification && changed ? CreateNotification(context, state, replaced, state) : null);
    }
}
