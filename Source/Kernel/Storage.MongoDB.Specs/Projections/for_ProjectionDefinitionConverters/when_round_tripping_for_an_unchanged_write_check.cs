// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections.Engine;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using static Cratis.Chronicle.Storage.MongoDB.Projections.Definitions.ProjectionDefinitionConverters;
using KernelDefinition = Cratis.Chronicle.Concepts.Projections.Definitions.ProjectionDefinition;
using StoredDefinition = Cratis.Chronicle.Storage.MongoDB.Projections.Definitions.ProjectionDefinition;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionDefinitionConverters;

/// <summary>
/// A registration reaches the kernel through the gRPC converter, which turns absent collections into empty ones, so the
/// incoming shape is the already-normalized one. A definition carrying null collections is stored as empty ones, differs,
/// and takes the normal write path.
/// </summary>
public class when_round_tripping_for_an_unchanged_write_check : given.a_populated_definition
{
    KernelDefinition _incoming;
    KernelDefinition _restored;

    void Establish() => _incoming = Restore(_definition) with { Version = "1.2.3", LastUpdated = new DateTimeOffset(2026, 12, 3, 10, 11, 12, TimeSpan.Zero) };

    void Because() => _restored = Restore(_incoming);

    static KernelDefinition Restore(KernelDefinition definition) =>
        BsonSerializer.Deserialize<StoredDefinition>(definition.ToMongoDB().ToBsonDocument()).ToKernel();

    [Fact] void should_keep_the_definition_digest() => ProjectionFactory.DefinitionDigestFor(_restored).ShouldEqual(ProjectionFactory.DefinitionDigestFor(_incoming));
    [Fact] void should_keep_the_version() => _restored.Version.ShouldEqual(_incoming.Version);
    [Fact] void should_keep_last_updated() => _restored.LastUpdated.ShouldEqual(_incoming.LastUpdated);
    [Fact] void should_not_mark_legacy_storage_fields() => _restored.HasLegacyStorageFields.ShouldEqual(_incoming.HasLegacyStorageFields);
}
