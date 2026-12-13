// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Patterns;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Patterns;

/// <summary>
/// Represents an implementation of <see cref="IPatternCaptureSubscriber"/> that extracts the contextual facts of
/// every event it observes and hands them to the <see cref="IPatternMiner"/> of its event store and namespace.
/// </summary>
/// <param name="extractor">The <see cref="IEventFeatureExtractor"/> for reading an event's contextual facts.</param>
/// <param name="options">The <see cref="IOptions{TOptions}"/> holding the <see cref="ChronicleOptions"/> that say where capture is on.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <remarks>
/// <para>
/// The subscriber is an adapter between the observer machinery and the miner: it extracts features and forwards
/// each delivered batch as one call to the miner grain resolved by its own key's event store and namespace. That
/// resolution is what keeps behavior isolated - the same scope name in two stores or two tenants' namespaces
/// reaches two different miner grains and can never count into one sketch. Sketches, restoration, and deferred
/// persistence all live on the miner.
/// </para>
/// <para>
/// A failed hand-off is reported as this observer's failure and nothing more - mining is derived, secondary
/// information, and a failure here must not stop the event sequence being observed for everything else. The miner
/// counts nothing when it fails, so the redelivered batch counts nothing twice.
/// </para>
/// </remarks>
public class PatternCaptureSubscriber(
    IEventFeatureExtractor extractor,
    IOptions<ChronicleOptions> options,
    ILogger<PatternCaptureSubscriber> logger) : Grain, IPatternCaptureSubscriber
{
    ObserverSubscriberKey _key = ObserverSubscriberKey.Unspecified;
    IPatternMiner _miner = null!;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _key = ObserverSubscriberKey.Parse(this.GetPrimaryKeyString());
        _miner = GrainFactory.GetGrain<IPatternMiner>(new PatternMinerKey(_key.EventStore, _key.Namespace));
        return base.OnActivateAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context)
    {
        var page = await OnNextPartitions([new ObserverPartitionBatch(partition, [.. events])], context);
        return page.Results[partition];
    }

    /// <inheritdoc/>
    public async Task<ObserverPageResult> OnNextPartitions(IReadOnlyList<ObserverPartitionBatch> batches, ObserverSubscriberContext context)
    {
        var results = new Dictionary<Key, ObserverSubscriberResult>();
        var extracted = new List<(Key Partition, EventFeatures[] Features, EventSequenceNumber Last)>();

        foreach (var batch in batches)
        {
            if (batch.Events.Count == 0)
            {
                results[batch.Partition] = ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable);
                continue;
            }

            var last = batch.Events[^1].Context.SequenceNumber;

            // Capture that was switched off after the observer subscribed: the observer still delivers, and what it
            // delivers is dropped before the miner - and with it the miner's grain and storage - is ever involved.
            if (!options.Value.PatternDetection.IsEnabledFor(_key.EventStore.Value, _key.Namespace.Value))
            {
                results[batch.Partition] = ObserverSubscriberResult.Ok(last);
                continue;
            }

            try
            {
                var features = batch.Events
                    .Select(extractor.Extract)
                    .Where(feature => feature.GroupingKey.IsSpecified)
                    .ToArray();
                extracted.Add((batch.Partition, features, last));
            }
            catch (Exception ex)
            {
                results[batch.Partition] = Failed(ex);
            }
        }

        var toMine = extracted.SelectMany(_ => _.Features).ToArray();
        if (toMine.Length > 0)
        {
            try
            {
                // One call for the whole page. The miner counts nothing when it fails, so a failure here fails every
                // partition that contributed and the redelivery counts nothing twice.
                await _miner.Mine(toMine);
            }
            catch (Exception ex)
            {
                var failure = Failed(ex);
                foreach (var (partition, features, _) in extracted.Where(_ => _.Features.Length > 0))
                {
                    results[partition] = failure;
                }
            }
        }

        foreach (var (partition, _, last) in extracted)
        {
            results.TryAdd(partition, ObserverSubscriberResult.Ok(last));
        }

        return new ObserverPageResult(results);
    }

    ObserverSubscriberResult Failed(Exception ex)
    {
        logger.FailedCapturingPatterns(_key.EventStore, _key.Namespace, ex);
        return new ObserverSubscriberResult(
            ObserverSubscriberState.Failed,
            EventSequenceNumber.Unavailable,
            ex.GetAllMessages(),
            ex.StackTrace ?? string.Empty);
    }
}
