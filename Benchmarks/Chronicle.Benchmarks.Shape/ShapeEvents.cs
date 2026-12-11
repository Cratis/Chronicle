// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Lazily generates per-namespace events without rebuilding the catalog or retaining payloads.
/// </summary>
/// <param name="catalog">The shared catalog of workload definitions.</param>
/// <param name="eventSeed">The seed for event draws, independent of the catalog seed.</param>
public sealed class ShapeEvents(ShapeCatalog catalog, ulong eventSeed)
{
    /// <summary>
    /// The default seed for event draws.
    /// </summary>
    public const ulong DefaultSeed = 1;

    /// <summary>
    /// Generates one namespace from the start, independently of other enumerations.
    /// </summary>
    /// <param name="index">The zero-based namespace index in the catalog.</param>
    /// <returns>The events in sequence order.</returns>
    public IEnumerable<ShapeEvent> ForNamespace(int index)
    {
        var name = catalog.Namespaces[index];
        var random = ShapeRandom.For(eventSeed, string.Create(CultureInfo.InvariantCulture, $"events:{index}"));
        var settings = catalog.Profile.Events;
        var groups = new ZipfTable(catalog.EventSourceTypes.Length);
        var instances = new ZipfTable(settings.EventSourcesPerType);
        var eventTypeWeights = catalog.EventSourceTypes.Select(group => new ZipfTable(group.EventTypeIds.Length)).ToArray();
        var types = catalog.EventTypes.ToDictionary(type => type.Id, StringComparer.Ordinal);
        var payloads = catalog.EventTypes.Select(type => type.Properties).Distinct().ToDictionary(count => count, count => new ShapePayload(count));
        var tagDraws = new ShapeTags(settings);
        var seen = new HashSet<(int Group, int Instance)>();
        var occurred = settings.Start;
        var correlationNumber = 0;
        for (var position = 0; position < settings.PerNamespace; position++)
        {
            var groupIndex = groups.Sample(random);
            var instance = instances.Sample(random);
            var group = catalog.EventSourceTypes[groupIndex];
            var sourceId = ShapeIdentifiers.GuidFrom(string.Create(CultureInfo.InvariantCulture, $"event-source:{name}:{groupIndex}:{instance}")).ToString("D");
            var rank = seen.Add((groupIndex, instance)) ? 0 : eventTypeWeights[groupIndex].Sample(random);
            var eventType = types[group.EventTypeIds[rank]];
            var sourceType = group.IsExplicit ? group.Name : "Default";
            var streamId = group.StreamType is null ? "Default" : string.Create(CultureInfo.InvariantCulture, $"stream-{random.Next(catalog.Profile.StreamsPerSource)}");
            var tags = tagDraws.Tags(random);
            var namedTags = tagDraws.NamedTags(random);
            var subject = group.CarriesSubjects
                ? ShapeIdentifiers.GuidFrom(string.Create(CultureInfo.InvariantCulture, $"subject:{name}:{groupIndex}:{instance}")).ToString("D")
                : null;
            occurred = occurred.AddTicks(random.Next((2 * settings.MeanGapMilliseconds) + 1) * TimeSpan.TicksPerMillisecond);
            if (random.PerMille(settings.CorrelationBreakPerMille))
            {
                correlationNumber++;
            }

            var correlation = ShapeIdentifiers.GuidFrom(string.Create(CultureInfo.InvariantCulture, $"correlation:{name}:{correlationNumber}"));
            var content = payloads[eventType.Properties].Draw(random, settings.Payload);
            yield return new ShapeEvent(
                name,
                (ulong)position,
                eventType.Id,
                eventType.Generation,
                sourceType,
                sourceId,
                group.StreamType ?? "All",
                streamId,
                tags,
                namedTags,
                subject,
                correlation,
                occurred,
                content);
        }
    }

    /// <summary>
    /// Generates all namespaces in catalog order.
    /// </summary>
    /// <returns>The events ordered by namespace and position.</returns>
    public IEnumerable<ShapeEvent> All() => Enumerable.Range(0, catalog.Namespaces.Length).SelectMany(ForNamespace);
}
