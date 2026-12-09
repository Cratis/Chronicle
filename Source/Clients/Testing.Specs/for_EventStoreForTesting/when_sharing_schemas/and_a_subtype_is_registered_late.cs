// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Testing.Events;
using Cratis.Chronicle.Testing.for_EventStoreForTesting.given;
using Cratis.Serialization;

namespace Cratis.Chronicle.Testing.for_EventStoreForTesting.when_sharing_schemas;

[Collection(nameof(schema_sharing_collection))]
public class and_a_subtype_is_registered_late : Specification
{
    readonly InMemoryClientArtifactsProvider _artifacts = new() { EventTypes = [typeof(ShapeRecorded)] };
    EventStoreForTesting _first;
    int? _radius;

    void Establish() => _first = new(null, _artifacts);

    void Because()
    {
        GeneratedTypeDiscoveryRegistry.Register(new LateSubtypeProvider(CreateLateSubtype()));

        using var second = new EventStoreForTesting(null, _artifacts);
        var eventType = second.EventTypes.GetEventTypeFor(typeof(ShapeRecorded));
        var schema = second.EventTypes.GetSchemaFor(eventType.Id);
        var content = new JsonObject { ["shape"] = new JsonObject { ["name"] = "circle", ["radius"] = 5 } };
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var roundTripped = converter.ToJsonObject(converter.ToExpandoObject(content, schema), schema);
        _radius = roundTripped["shape"]?["radius"]?.GetValue<int>();
    }

    [Fact] void should_keep_the_late_subtypes_fields_in_the_second_store() => _radius.ShouldEqual(5);

    void Destroy() => _first.Dispose();

    static Type CreateLateSubtype()
    {
        // Emit the subtype so the spec assembly's generated provider cannot discover it before registration.
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("TestingCatalogLateSubtype"), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule("Main").DefineType("LateCircle", TypeAttributes.Public, typeof(Circle));
        var attribute = typeof(DerivedTypeAttribute).GetConstructor([typeof(string), typeof(Type)])!;
        type.SetCustomAttribute(new CustomAttributeBuilder(attribute, ["testing-catalog-late-circle", typeof(IShape)]));
        return type.CreateType()!;
    }

    public interface IShape
    {
        string Name { get; }
    }

    public class Circle : IShape
    {
        public string Name { get; set; } = "circle";
        public int Radius { get; set; }
    }

    [EventType("testing-catalog-late-subtype-shape-recorded")]
    public record ShapeRecorded(IShape Shape);

    sealed class LateSubtypeProvider(Type subtype) : ICanProvideAssembliesForDiscovery
    {
        public IEnumerable<Assembly> Assemblies => [subtype.Assembly];

        public IEnumerable<Type> DefinedTypes => [subtype];

        public void Initialize()
        {
        }
    }
}
