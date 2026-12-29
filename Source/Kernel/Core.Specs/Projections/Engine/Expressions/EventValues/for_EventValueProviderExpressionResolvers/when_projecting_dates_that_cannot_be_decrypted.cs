// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues.for_EventValueProviderExpressionResolvers;

public class when_projecting_dates_that_cannot_be_decrypted : given.an_appended_event
{
    [Theory]
    [InlineData("compliance", "PII")]
    [InlineData("security", "EncryptedSubject")]
    async Task should_project_null_to_an_unprotected_date(string category, string type)
    {
        var schema = await JsonSchema.FromJsonAsync($$$$"""
            {"type":"object","properties":{"day":{"type":"string","format":"date","{{{{category}}}}":[{"metadataType":"{{{{type}}}}","details":""}]}}}
            """);
        var protection = new SubjectProtection();
        var formats = new TypeFormats();
        var converter = new ExpandoObjectConverter(formats);
        var context = @event.Context with { EventStore = "store", Namespace = "tenant", Subject = "subject" };
        var encrypted = await protection.Manager.Apply(context.EventStore, context.Namespace, schema, "subject", new JsonObject { ["day"] = "2026-12-29" });
        var stored = @event with { Context = context, Content = converter.ToExpandoObject(encrypted, schema) };
        var compliance = new EventCompliance(protection.ManagerWithWrongKey(), converter, new OwnGenerationSchemaCache());
        var released = await compliance.Release(stored, schema);

        var resolvers = new EventValueProviderExpressionResolvers(formats, NullLogger<EventValueProviderExpressionResolvers>.Instance);
        var projectedDay = resolvers.Resolve(new JsonSchemaProperty { Type = JsonObjectType.String, Format = "date" }, "day")(released);

        projectedDay.ShouldBeNull();
    }
}
