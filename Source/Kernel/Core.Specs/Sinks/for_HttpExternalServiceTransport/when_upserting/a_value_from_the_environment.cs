// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class a_value_from_the_environment : given.a_members_service
{
    Func<string, string?> _original;

    void Establish()
    {
        _original = ExternalServiceRequestShape.ReadEnvironment;
        ExternalServiceRequestShape.ReadEnvironment = name => name == "CHRONICLE_SPEC_MEMBER_SECRET" ? "s3cret" : null;
    }

    async Task Because() => await _transport.Upsert("PutSecretMember", _key, new JsonObject { ["DisplayName"] = "Ada" }, _call, CancellationToken.None);

    void Destroy() => ExternalServiceRequestShape.ReadEnvironment = _original;

    [Fact] void should_send_the_value_of_the_variable() => JsonNode.Parse(_body)!["password"]!.GetValue<string>().ShouldEqual("s3cret");
}
