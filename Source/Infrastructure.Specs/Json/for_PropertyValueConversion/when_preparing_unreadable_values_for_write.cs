// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Json.for_PropertyValueConversion;

public class when_preparing_unreadable_values_for_write : Specification
{
    const string Unreadable = "unreadable";
    readonly TypeFormats _formats = new();

    [Theory]
    [InlineData(JsonObjectType.String, "guid", Unreadable)]
    [InlineData(JsonObjectType.String, "date-time", Unreadable)]
    [InlineData(JsonObjectType.String, "date", null)]
    [InlineData(JsonObjectType.String, "int32", Unreadable)]
    [InlineData(JsonObjectType.Integer, "int32", null)]
    [InlineData(JsonObjectType.Boolean, null, null)]
    void should_only_keep_legacy_key_text_in_a_document(JsonObjectType type, string? format, string? expected) =>
        PrepareMember(type, format, Unreadable).ShouldEqual(expected);

    [Fact]
    void should_clear_an_unreadable_scalar_guid() => PropertyValueConversion.PrepareForWrite(
        new JsonSchema { Type = JsonObjectType.String, Format = "guid" }, _formats, Unreadable).ShouldBeNull();

    [Fact]
    void should_keep_a_local_timestamp_unchanged_in_a_document()
    {
        var local = new DateTime(2026, 12, 29, 21, 30, 0, DateTimeKind.Local);
        var value = (DateTime)PrepareMember(JsonObjectType.String, "date-time", local)!;

        value.ShouldEqual(local);
        value.Kind.ShouldEqual(DateTimeKind.Local);
    }

    object? PrepareMember(JsonObjectType type, string? format, object member)
    {
        var property = new JsonObject { ["type"] = type.ToString().ToLowerInvariant() };
        if (format is not null) property["format"] = format;
        var schema = JsonSchema.FromJson(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["member"] = property }
        }.ToJsonString());
        var document = new ExpandoObject();
        ((IDictionary<string, object?>)document)["member"] = member;

        return ((IDictionary<string, object?>)PropertyValueConversion.PrepareForWrite(schema, _formats, document)!)["member"];
    }
}
