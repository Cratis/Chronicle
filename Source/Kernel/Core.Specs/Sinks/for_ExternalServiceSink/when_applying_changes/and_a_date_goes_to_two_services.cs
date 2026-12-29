// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_a_date_goes_to_two_services : given.a_sink_for_two_services
{
    const string Key = "customer-1";

    protected override JsonSchema Schema => JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string"},"born":{"type":"string","format":"date"}}}""");

    [Theory]
    [InlineData("Grace", "1990-01-02", null, null)]
    [InlineData("Ada", "1990-01-02", """{"name":"Grace"}""", """{"name":"Grace"}""")]
    [InlineData("Grace", "1990-01-01", """{"born":"1990-01-02"}""", """{"born":"1990-01-02"}""")]
    [InlineData("Grace", "1990-01-02", null, """{"name":"Grace"}""", "Ada")]
    public async Task should_patch_each_service_with_only_what_differs(string name, string born, string? firstPatch, string? secondPatch, string? secondName = null)
    {
        _transport.Stored[Key] = new JsonObject { ["name"] = name, ["born"] = $"{born}T00:00:00+02:00" };
        _second.Stored[Key] = new JsonObject { ["name"] = secondName ?? name, ["born"] = $"{born}T00:00:00-05:00" };
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["name"] = "Grace";
        ((IDictionary<string, object?>)state)["born"] = new DateOnly(1990, 1, 2);

        var failures = await _sink.ApplyChanges(Key, Fold(state, 5), 5);

        failures.ShouldBeEmpty();
        PatchesTo(_transport).ShouldEqual(Expected(firstPatch));
        PatchesTo(_second).ShouldEqual(Expected(secondPatch));
    }

    static string[] Expected(string? patch) => patch is null ? [] : [patch];

    static string[] PatchesTo(given.recording_transport transport)
    {
        var operation = new ExternalServiceOperation(ExternalServiceOperationRole.Upsert, "PATCH", "/customers/{key}", Body: ExternalServiceOperationBody.MergePatch);
        return [.. transport.Upserts.Zip(transport.ReadBackWithWrites, (write, current) =>
            ExternalServiceRequestShape.Body(operation, write.State!, current, Service, "PutCustomer")!.ToJsonString())];
    }
}
