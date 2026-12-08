// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Contracts.Compliance;

namespace Cratis.Chronicle.Services.Compliance.for_ComplianceService.when_releasing_many;

public class and_every_item_is_valid : given.a_compliance_service
{
    ReleaseManyResponse _result;

    async Task Because()
    {
        var second = JsonNode.Parse(request.Payload)!.AsObject();
        second["position"] = 2;
        _result = await service.ReleaseMany(new()
        {
            EventStore = request.EventStore,
            Namespace = request.Namespace,
            Schema = request.Schema,
            Strict = true,
            Items =
            [
                new() { Subject = request.Subject, Payload = request.Payload },
                new() { Subject = request.Subject, Payload = second.ToJsonString() }
            ]
        });
    }

    [Fact] void should_release_both_items() => _result.Results.Select(item => (item.HasError, item.Strict, (string?)JsonNode.Parse(item.Payload)!["name"]))
        .ShouldEqual([(false, true, SensitiveValue), (false, true, SensitiveValue)]);

    [Fact] void should_keep_results_in_request_order() => _result.Results.Select(item => (int?)JsonNode.Parse(item.Payload)!["position"])
        .ShouldEqual([null, 2]);
}
