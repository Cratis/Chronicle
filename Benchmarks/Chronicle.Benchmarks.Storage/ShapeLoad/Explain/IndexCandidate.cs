// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>An audit candidate and the exact kernel shapes used to evaluate it.</summary>
/// <param name="Id">Audit label.</param>
/// <param name="Kind">Audit classification.</param>
/// <param name="Providers">Engines covered by this row.</param>
/// <param name="Name">Audit index name or key specification.</param>
/// <param name="Shapes">Kernel read shapes or append probe.</param>
internal sealed record IndexCandidate(string Id, CandidateKind Kind, StorageProvider[] Providers, string Name, ShapeQuery[] Shapes)
{
    /// <summary>Selects the counterfactual for an applicable provider.</summary>
    /// <param name="provider">The fixture engine.</param>
    /// <returns>The index change, if any.</returns>
    internal IndexVariant Variant(StorageProvider provider) => Id switch
    {
        "A1" when provider == StorageProvider.SqlServer => IndexVariant.Baseline,
        "A2" when provider != StorageProvider.PostgreSql => IndexVariant.Baseline,
        _ when Kind == CandidateKind.Drop || Id == "A4" => IndexVariant.Remove,
        _ => IndexVariant.Create
    };

    /// <summary>Resolves fixture-specific relation and index names.</summary>
    /// <param name="location">The loaded sequence's physical location.</param>
    /// <param name="provider">The fixture engine.</param>
    /// <returns>The index descriptors.</returns>
    internal CandidateIndex[] Resolve(string location, StorageProvider provider)
    {
        var table = provider == StorageProvider.Mongo ? location.Split('/')[1] : location;
        return Id switch
        {
            "D7" => [new(table, $"IX_{table}_SequenceNumber", [])],
            "D8" => [new(EventSequenceMigrator.NamedTagsTable, Name, [])],
            "D9" => [new(table, $"IX_{table}_EventSourceId", [])],
            "A1" => [new(table, "bench4b_type_sequence", ["Type", "SequenceNumber"])],
            "A2" => [new(table, "bench4b_tags_trgm", ["Tags"], Trigram: true)],
            "A3" => [new(table, "bench4b_correlation", [provider == StorageProvider.Mongo ? "correlationId" : "CorrelationId"])],
            "A4" => [new(table, $"IX_{table}_Occurred", []), new(table, PhysicalName($"IX_{table}_EventStreamType_EventStreamId", provider), [])],
            _ => [new(table, Name, [])]
        };
    }

    static string PhysicalName(string name, StorageProvider provider)
    {
        // Benchmark relation and index names are ASCII. PostgreSQL truncates identifiers to 63 bytes.
        return provider == StorageProvider.PostgreSql && name.Length > 63 ? name[..63] : name;
    }
}
