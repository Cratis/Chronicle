// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Occurrences;

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainKeys;

public class when_matching_grain_keys : Specification
{
    public static TheoryData<GrainId, bool> Keys => new()
    {
        { SequenceGrain("store", "tenant"), true },
        { GrainId.Create(GrainType.Create("appendedeventsqueue"), GrainIdKeyExtensions.CreateIntegerKey(0, new EventSequenceKey("event-log", "store", "tenant"))), true },
        { GrainId.Create(GrainType.Create("recommendations"), GrainIdKeyExtensions.CreateGuidKey(Guid.Empty, "store#tenant")), true },
        { GrainId.Create("occurrencequeue", JsonSerializer.Serialize(new OccurrenceQueueKey("store", "tenant", "trigger"))), true },
        { SequenceGrain("store", "TeNaNt"), true },
        { SequenceGrain("store", "another-tenant"), false },
        { SequenceGrain("another-store", "tenant"), false },
        { SequenceGrain("Store", "tenant"), false },
        { GrainId.Create("namespaces", "store"), false },
        { GrainId.Create("occurrencequeue", JsonSerializer.Serialize(new OccurrenceQueueKey("store", null, "trigger"))), false },
        { GrainId.Create("occurrencequeue", "{#store#tenant"), false },
    };

    [Theory]
    [MemberData(nameof(Keys))]
    void should_match_only_keys_of_the_namespace(GrainId id, bool matches) => NamespaceGrainKeys.BelongsTo(id, "store", "tenant").ShouldEqual(matches);

    static GrainId SequenceGrain(string store, string @namespace) => GrainId.Create("eventsequence", new EventSequenceKey("event-log", store, @namespace));
}
