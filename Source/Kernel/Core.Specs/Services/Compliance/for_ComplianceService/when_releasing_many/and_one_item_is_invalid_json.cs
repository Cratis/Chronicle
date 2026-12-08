// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Contracts.Compliance;

namespace Cratis.Chronicle.Services.Compliance.for_ComplianceService.when_releasing_many;

public class and_one_item_is_invalid_json : given.a_compliance_service
{
    ReleaseManyResponse _result;

    async Task Because() => _result = await service.ReleaseMany(new()
    {
        EventStore = request.EventStore,
        Namespace = request.Namespace,
        Schema = request.Schema,
        Items =
        [
            new() { Subject = request.Subject, Payload = "{" },
            new() { Subject = request.Subject, Payload = request.Payload }
        ]
    });

    [Fact] void should_fail_only_the_invalid_item() => _result.Results.Select(item => item.HasError).ShouldEqual([true, false]);

    [Fact] void should_release_the_valid_item() => ((string?)JsonNode.Parse(_result.Results[1].Payload)!["name"]).ShouldEqual(SensitiveValue);
}
