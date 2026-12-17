// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers;

public class when_deferring_a_child_for_a_missing_nested_parent : Specification
{
    static readonly EventType _childCreated = new("child-created", 1);
    static readonly EventType _parentCreated = new("parent-created", 1);
    static readonly JsonSchema _rootSchema = JsonSchema.FromJson("""
        {
          "type": "object",
          "properties": {
            "features": { "type": "array", "items": { "type": "object", "properties": {
              "id": { "type": "integer", "format": "int64" },
              "slices": { "type": "array", "items": { "type": "object", "properties": {
                "id": { "type": "string" },
                "sliceKey": { "type": "string", "format": "guid" },
                "steps": { "type": "array", "items": { "type": "object", "properties": {
                  "id": { "type": "string" }
                } } }
              } } }
            } } }
          }
        }
        """);
    static readonly ReadModelDefinition _readModel = new(
        "model",
        "model",
        "Model",
        ReadModelOwner.None,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = _rootSchema },
        []);

    [Theory]
    [InlineData(3, "00042", "42")]
    [InlineData(4, "{28E431C0-2909-49FA-9894-3350929E741F}", "28e431c0-2909-49fa-9894-3350929e741f")]
    public async Task should_render_the_deferred_parent_key_using_its_type_in_the_root_schema(int levels, string parentId, string canonicalKey)
    {
        var root = CreateProjection(PropertyPath.Root, _rootSchema, "id");
        var feature = CreateProjection(root.ChildrenPropertyPath.AddArrayIndex("features"), ItemSchema(_rootSchema, "features"), "id", root);
        var slice = CreateProjection(feature.ChildrenPropertyPath.AddArrayIndex("slices"), ItemSchema(feature.TargetReadModelSchema, "slices"), "sliceKey", feature);
        var child = levels == 3 ? slice : CreateProjection(slice.ChildrenPropertyPath.AddArrayIndex("steps"), ItemSchema(slice.TargetReadModelSchema, "steps"), "id", slice);
        child.OwnEventTypes.Returns([_childCreated]);

        var storage = Substitute.For<IEventSequenceStorage>();
        storage.GetHeadSequenceNumber(Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>()).Returns(EventSequenceNumber.Unavailable);
        var sink = Substitute.For<ISink>();
        sink.TryFindRootKeyByChildValue(Arg.Any<PropertyPath>(), Arg.Any<object>()).Returns(Option<Key>.None());
        var resolvers = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        var resolve = resolvers.FromParentHierarchy(child, resolvers.FromEventSourceId, resolvers.FromEventValueProvider(EventValueProviders.EventContent("parentId")), child.IdentifiedByProperty);
        var @event = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_childCreated, 5) with { Content = new { parentId }.AsExpandoObject() };

        var deferred = (DeferredKey)await resolve(storage, sink, @event);

        deferred.Future.CanonicalParentKey.ShouldEqual(canonicalKey);
        deferred.Future.ParentKey.Value.ShouldEqual(parentId);
    }

    static IProjection CreateProjection(PropertyPath collection, JsonSchema schema, PropertyPath identifiedBy, IProjection? parent = null)
    {
        var projection = Substitute.For<IProjection>().ReleasingEventsAsStored();
        projection.Identifier.Returns((ProjectionId)"projection");
        projection.Path.Returns((ProjectionPath)collection.Path);
        projection.Parent.Returns(parent);
        projection.HasParent.Returns(parent is not null);
        projection.ChildrenPropertyPath.Returns(collection);
        projection.IdentifiedByProperty.Returns(identifiedBy);
        projection.OwnEventTypes.Returns([_parentCreated]);
        projection.ReadModel.Returns(_readModel);
        projection.TargetReadModelSchema.Returns(schema);
        return projection;
    }

    static JsonSchema ItemSchema(JsonSchema schema, string collection) => schema.Properties[collection].Item!.ActualSchema;
}
