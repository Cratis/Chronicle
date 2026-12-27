// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias Client;

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Connections;
using Cratis.Geospatial;
using Cratis.Serialization;
using ClientChronicleClient = Client::Cratis.Chronicle.ChronicleClient;
using ClientChronicleOptions = Client::Cratis.Chronicle.ChronicleOptions;
using ClientMetadataResolver = Client::Cratis.Chronicle.Compliance.IComplianceMetadataResolver;
using ClientSchemaGenerator = Client::Cratis.Chronicle.Schemas.JsonSchemaGenerator;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;

public class when_releasing_values_for_the_client : Specification
{
    [Theory]
    [InlineData(typeof(Guid), typeof(Guid?), "\"6936c08e-530d-4fa7-a642-1aa69fbd2e6f\"", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData(typeof(DateTime), typeof(DateTime?), "\"2026-05-01T12:30:00Z\"", "\"0001-01-01T00:00:00\"")]
    [InlineData(typeof(DateTimeOffset), typeof(DateTimeOffset?), "\"2026-05-01T12:30:00+02:00\"", "\"0001-01-01T00:00:00+00:00\"")]
    [InlineData(typeof(DateOnly), typeof(DateOnly?), "\"2026-05-01\"", "\"0001-01-01\"")]
    [InlineData(typeof(TimeOnly), typeof(TimeOnly?), "\"12:30:00.0000000\"", "\"00:00:00.0000000\"")]
    [InlineData(typeof(TimeSpan), typeof(TimeSpan?), "\"00:15:00\"", "\"00:00:00\"")]
    [InlineData(typeof(ProtectedId), null, "\"6936c08e-530d-4fa7-a642-1aa69fbd2e6f\"", "\"00000000-0000-0000-0000-000000000000\"", "null", typeof(RequiredIds))]
    [InlineData(typeof(ProtectedInstant), null, "\"2026-05-01T12:30:00+02:00\"", "\"0001-01-01T00:00:00+00:00\"", "null", typeof(RequiredInstants))]
    [InlineData(typeof(Uri), null, "\"https://example.com\"", "null")]
    [InlineData(typeof(Point), null, "{\"type\":\"Point\",\"coordinates\":[1,2]}", "null")]
    [InlineData(typeof(LineString), null, "{\"type\":\"LineString\",\"coordinates\":[[1,2],[3,4]]}", "null")]
    [InlineData(typeof(Polygon), null, "{\"type\":\"Polygon\",\"coordinates\":[[[1,2],[3,4],[5,6],[1,2]]]}", "null")]
    [InlineData(typeof(byte[]), null, "\"AQI=\"", "\"\"", "\"\"")]
    [InlineData(typeof(string), null, "\"unchanged\"", "\"\"", "\"\"")]
    [InlineData(typeof(int), typeof(int?), "42", "0")]
    [InlineData(typeof(bool), typeof(bool?), "true", "false")]
    async Task should_read_a_released_value_in_every_position(Type type, Type? optionalType, string original, string erased, string optionalErased = "null", Type? requiredModel = null)
    {
        using var client = CreateClient();
        var options = client.Options.JsonSerializerOptions;
        var optionalModel = (optionalType is null ? typeof(OptionalReferences<>) : typeof(Values<>)).MakeGenericType(optionalType ?? type);
        await Verify(requiredModel ?? typeof(Values<>).MakeGenericType(type), original, erased, options);

        // The schema of a list of concepts does not say that an item can be null, so an erased item gets the zero value.
        await Verify(optionalModel, original, optionalErased, options, requiredModel is null ? null : erased);
    }

    [Theory]
    [InlineData(typeof(Point), """{"type":"Point","coordinates":[1,2]}""")]
    [InlineData(typeof(LineString), """{"type":"LineString","coordinates":[[1,2],[3,4]]}""")]
    [InlineData(typeof(Polygon), """{"type":"Polygon","coordinates":[[[1,2],[3,4],[5,6],[1,2]]]}""")]
    async Task should_keep_the_empty_geospatial_marker_for_in_kernel_consumers(Type type, string original)
    {
        var schema = SchemaFor(typeof(Member<>).MakeGenericType(type));
        Mark(schema.Properties["value"]);
        var fixture = new given.ClientReleaseFixture(schema);
        var payload = new JsonObject { ["value"] = JsonNode.Parse(original) };
        var stored = await fixture.Store(payload, "erased", 1, erased: true);

        var released = await fixture.Compliance.Release([stored], new Dictionary<EventType, EventTypeSchema>
        {
            [stored.Context.EventType] = fixture.Registration
        });

        JsonSerializer.SerializeToElement(released.Single().Content).GetProperty("value").EnumerateObject().Count().ShouldEqual(0);
    }

    internal static ClientChronicleClient CreateClient()
    {
        var connection = Substitute.For<IChronicleConnection>();
        connection.Lifecycle.Returns(Substitute.For<IConnectionLifecycle>());
        return new(connection, new ClientChronicleOptions { AutoDiscoverAndRegister = false }, namingPolicy: new CamelCaseNamingPolicy());
    }

    internal static JsonSchema SchemaFor(Type type) => new ClientSchemaGenerator(Substitute.For<ClientMetadataResolver>(), new CamelCaseNamingPolicy()).Generate(type);

    internal static void Mark(JsonSchema schema) => schema.ExtensionData = new Dictionary<string, object?>
    {
        [ComplianceJsonSchemaExtensions.ComplianceKey] = new ComplianceSchemaMetadata[] { new(ComplianceMetadataType.PII.Value, string.Empty) }
    };

    static async Task Verify(Type model, string original, string erased, JsonSerializerOptions options, string? erasedItem = null)
    {
        var schema = SchemaFor(model);
        Mark(schema.Properties["value"]);
        Mark(schema.Properties["items"].ActualTypeSchema.Item!);
        Mark(schema.Properties["nested"].ActualTypeSchema.Properties["value"]);
        var fixture = new given.ClientReleaseFixture(schema);
        var payload = JsonNode.Parse($$$"""{"value":{{{original}}},"items":[{{{original}}}],"nested":{"value":{{{original}}}}}""")!.AsObject();
        var live = await fixture.Store(payload, "live", 1, erased: false);
        var erasedEvent = await fixture.Store(payload, "erased", 2, erased: true);
        var page = (await fixture.ReadForClient(options, live, erasedEvent)).ToArray();

        Read(page[0].Content).ShouldEqual(Read(payload.ToJsonString()));
        Read(page[1].Content).ShouldEqual(Read($$$"""{"value":{{{erased}}},"items":[{{{erasedItem ?? erased}}}],"nested":{"value":{{{erased}}}}}"""));

        string Read(string json) => JsonSerializer.Serialize(JsonSerializer.Deserialize(json, model, options), model, options);
    }

    public record ProtectedId(Guid Value) : ConceptAs<Guid>(Value);
    public record ProtectedInstant(DateTimeOffset Value) : ConceptAs<DateTimeOffset>(Value);
#pragma warning disable CA1819 // The specs cover array properties, as clients declare them
    public record RequiredIds(ProtectedId Value, ProtectedId[] Items, RequiredIdMember Nested);
    public record RequiredIdMember(ProtectedId Value);
    public record RequiredInstants(ProtectedInstant Value, ProtectedInstant[] Items, RequiredInstantMember Nested);
    public record RequiredInstantMember(ProtectedInstant Value);
    public record Values<T>(T Value, T[] Items, Member<T> Nested);
    public record Member<T>(T Value);
    public record OptionalReferences<T>(T? Value, T?[] Items, OptionalMember<T> Nested)
        where T : class;
#pragma warning restore CA1819
    public record OptionalMember<T>(T? Value)
        where T : class;
}
