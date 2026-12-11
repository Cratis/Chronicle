// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Settings used to draw the event stream independently for each namespace.
/// </summary>
/// <param name="PerNamespace">The number of events per namespace.</param>
/// <param name="EventSourcesPerType">The size of each source group's pool of entities.</param>
/// <param name="Start">The timestamp from which the workload begins.</param>
/// <param name="MeanGapMilliseconds">The mean gap between events.</param>
/// <param name="TaggedPerMille">The share of events with tags.</param>
/// <param name="MaxTagsPerEvent">The maximum number of tags per tagged event.</param>
/// <param name="TagVocabulary">The number of distinct tags available.</param>
/// <param name="NamedTaggedPerMille">The share of events with a named tag.</param>
/// <param name="NamedTagNames">The number of distinct named tag names available.</param>
/// <param name="NamedTagValues">The number of distinct named tag values available.</param>
/// <param name="CorrelationBreakPerMille">The chance per event of starting a new correlation.</param>
/// <param name="Payload">The weighted payload size buckets, in draw order.</param>
public sealed record ShapeEventSettings(
    int PerNamespace,
    int EventSourcesPerType,
    DateTimeOffset Start,
    int MeanGapMilliseconds,
    int TaggedPerMille,
    int MaxTagsPerEvent,
    int TagVocabulary,
    int NamedTaggedPerMille,
    int NamedTagNames,
    int NamedTagValues,
    int CorrelationBreakPerMille,
    ImmutableArray<ShapePayloadBucket> Payload)
{
    /// <summary>
    /// Checks that the event settings can be used for the workload draws.
    /// </summary>
    /// <exception cref="InvalidShapeProfile">The event settings are invalid.</exception>
    internal void Validate()
    {
        const int maxMeanGap = int.MaxValue / 2;
        if (PerNamespace <= 0 || EventSourcesPerType <= 0 || MeanGapMilliseconds is <= 0 or > maxMeanGap ||
            MaxTagsPerEvent <= 0 || TagVocabulary <= 0 || NamedTagNames <= 0 || NamedTagValues <= 0)
        {
            throw new InvalidShapeProfile("Event counts and the mean gap must be positive and fit the event draws.");
        }

        if (MaxTagsPerEvent > TagVocabulary)
        {
            throw new InvalidShapeProfile("The maximum number of distinct tags cannot exceed the tag vocabulary.");
        }

        if (Payload.IsDefaultOrEmpty || Payload.Any(bucket => bucket is not { MinBytes: > 0, WeightPerMille: >= 0 } || bucket.MinBytes > bucket.MaxBytes) ||
            Payload.Sum(bucket => (long)bucket.WeightPerMille) != 1000)
        {
            throw new InvalidShapeProfile("Payload size ranges must be positive and ordered, with weights totaling 1000.");
        }

        ShapeProfile.ValidateShare(TaggedPerMille);
        ShapeProfile.ValidateShare(NamedTaggedPerMille);
        ShapeProfile.ValidateShare(CorrelationBreakPerMille);
    }
}
