// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_building_requests_with_secrets;

public class a_stored_secret : given.a_service_with_secrets
{
    JsonObject _sent;

    async Task Because()
    {
        StoreTheSecrets();
        await _transport.Upsert("Put", "c-1", new JsonObject { ["Name"] = "Ada" }, _call, CancellationToken.None);
        _sent = JsonNode.Parse(_body)!.AsObject();
    }

    [Fact] void should_send_the_header_from_the_secret() => _request.Headers.GetValues("X-Api-Key").Single().ShouldEqual(HeaderSecretValue);
    [Fact] void should_send_the_body_value_from_the_secret() => _sent["client_secret"]!.GetValue<string>().ShouldEqual(BodySecretValue);
    [Fact] void should_send_the_fixed_body_value_beside_it() => _sent["source"]!.GetValue<string>().ShouldEqual("chronicle");
    [Fact] void should_send_the_read_model() => _sent["Name"]!.GetValue<string>().ShouldEqual("Ada");
    [Fact] void should_send_a_per_instance_secret_named_with_the_key() => _request.Headers.GetValues("X-Customer-Token").Single().ShouldEqual(InstanceSecretValue);
}
