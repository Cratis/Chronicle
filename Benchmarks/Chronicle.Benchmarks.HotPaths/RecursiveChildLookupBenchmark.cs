// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Benchmarks.HotPaths;

/// <summary>
/// Measures repeated recursive child lookups, as used when resolving parent history during replay.
/// </summary>
[MemoryDiagnoser]
public class RecursiveChildLookupBenchmark
{
    static readonly EventType _childEvent = new("child-added", EventTypeGeneration.First);
    IProjection _parent = null!;

    /// <summary>
    /// Creates one projection with separate but equivalent parent and child schemas.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        const string schema = """
            {
                "title": "Feature", "type": "object",
                "properties": {
                    "id": { "type": "string", "format": "uuid" },
                    "children": { "type": "array", "items": { "title": "Feature", "type": "object" } }
                }
            }
            """;
        var parentSchema = JsonSchema.FromJson(schema);
        var childSchema = JsonSchema.FromJson(schema);
        EventType[] childEvents = [_childEvent];
        var child = BenchmarkNoOpProxy.Bind<IProjection>(name => name switch
        {
            "get_" + nameof(IProjection.TargetReadModelSchema) => childSchema,
            "get_" + nameof(IProjection.OwnEventTypes) => childEvents,
            _ => null
        });
        IProjection[] children = [child];
        _parent = BenchmarkNoOpProxy.Bind<IProjection>(name => name switch
        {
            "get_" + nameof(IProjection.TargetReadModelSchema) => parentSchema,
            "get_" + nameof(IProjection.OwnEventTypes) => Array.Empty<EventType>(),
            "get_" + nameof(IProjection.ChildProjections) => children,
            _ => null
        });
    }

    /// <summary>
    /// Resolves the owner of a parent event created by the recursive child projection.
    /// </summary>
    /// <returns>The projection that created the event.</returns>
    [Benchmark]
    public IProjection FindOwner() => RecursiveChildProjections.OwnerOf(_parent, _childEvent.Id);
}
