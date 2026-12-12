// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value.given;

public class a_sink_with_children : Specification
{
    protected InMemorySink _sink;

    void Establish()
    {
        var readModel = new ReadModelDefinition(
            "parent",
            "parents",
            "Parent",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
            []);
        _sink = new InMemorySink(readModel, new TypeFormats());
    }

    void Destroy() => _sink.Dispose();

    protected void StoreChild(string root, object key)
    {
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)["childId"] = key;
        var parent = new ExpandoObject();
        ((IDictionary<string, object?>)parent)["children"] = new[] { child };
        _sink.Collection[root] = parent;
    }
}
