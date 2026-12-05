// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Benchmarks.HotPaths;

/// <summary>
/// Measures repeated property snapshots on a shared schema.
/// </summary>
[MemoryDiagnoser]
public class JsonSchemaActualPropertiesBenchmark
{
    JsonSchema _schema = null!;

    /// <summary>
    /// Prepares the schema and warms the property cache.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        _schema = JsonSchema.FromJson("""
            {"properties":{"id":{"type":"string"},"name":{"type":"string"},"count":{"type":"integer"}}}
            """);
        _ = _schema.ActualProperties;
    }

    /// <summary>
    /// Reads the property snapshot.
    /// </summary>
    /// <returns>The property snapshot.</returns>
    [Benchmark]
    public IReadOnlyDictionary<string, JsonSchemaProperty> ReadActualProperties() => _schema.ActualProperties;
}
