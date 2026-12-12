// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_trying_to_find_root_key_by_child_value.given;

public class an_in_memory_sink : Specification
{
    protected InMemorySink _sink;

    void Establish()
    {
        var schema = new JsonSchema
        {
            Type = JsonObjectType.Object,
            Properties =
            {
                ["_id"] = new JsonSchemaProperty { Type = JsonObjectType.String },
                ["name"] = new JsonSchemaProperty { Type = JsonObjectType.String },
                ["children"] = new JsonSchemaProperty
                {
                    Type = JsonObjectType.Array,
                    Item = new JsonSchema
                    {
                        Type = JsonObjectType.Object,
                        Properties =
                        {
                            ["childId"] = new JsonSchemaProperty { Type = JsonObjectType.String },
                            ["name"] = new JsonSchemaProperty { Type = JsonObjectType.String }
                        }
                    }
                },
                ["configurations"] = new JsonSchemaProperty
                {
                    Type = JsonObjectType.Array,
                    Item = new JsonSchema
                    {
                        Type = JsonObjectType.Object,
                        Properties =
                        {
                            ["configurationId"] = new JsonSchemaProperty { Type = JsonObjectType.String },
                            ["name"] = new JsonSchemaProperty { Type = JsonObjectType.String },
                            ["hubs"] = new JsonSchemaProperty
                            {
                                Type = JsonObjectType.Array,
                                Item = new JsonSchema
                                {
                                    Type = JsonObjectType.Object,
                                    Properties =
                                    {
                                        ["hubId"] = new JsonSchemaProperty { Type = JsonObjectType.String },
                                        ["name"] = new JsonSchemaProperty { Type = JsonObjectType.String }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        };

        var readModelDefinition = new ReadModelDefinition(
            "test-read-model",
            "TestReadModel",
            "TestReadModel",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                { ReadModelGeneration.First, schema }
            },
            []);

        var typeFormats = Substitute.For<ITypeFormats>();
        _sink = new InMemorySink(readModelDefinition, typeFormats);
    }

    /// <summary>
    /// Stores a root document with the given top-level properties.
    /// </summary>
    /// <param name="rootKey">The key of the root document.</param>
    /// <param name="properties">The top-level properties of the document.</param>
    /// <returns>Awaitable task.</returns>
    protected Task Store(object rootKey, params (string Property, object? Value)[] properties)
    {
        Change[] changes =
        [
            new PropertiesChanged<ExpandoObject>(new ExpandoObject(), properties.Select(_ => new PropertyDifference(new PropertyPath(_.Property), null, _.Value)))
        ];
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns(changes);
        return _sink.ApplyChanges(new Key(rootKey, ArrayIndexers.NoIndexers), changeset, 1UL);
    }

    /// <summary>
    /// Creates a document with the given properties.
    /// </summary>
    /// <param name="properties">The properties of the document.</param>
    /// <returns>The document.</returns>
    protected static ExpandoObject Document(params (string Property, object? Value)[] properties)
    {
        var document = new ExpandoObject();
        var values = (IDictionary<string, object?>)document;
        foreach (var (property, value) in properties)
        {
            values[property] = value;
        }

        return document;
    }
}
