// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class an_environment_value_that_is_not_set : given.a_members_service
{
    Func<string, string?> _original;
    Exception _error;

    void Establish()
    {
        _original = ExternalServiceRequestShape.ReadEnvironment;
        ExternalServiceRequestShape.ReadEnvironment = _ => null;
    }

    async Task Because() => _error = await Catch.Exception(() => _transport.Upsert("PutSecretMember", _key, new JsonObject { ["DisplayName"] = "Ada" }, _call, CancellationToken.None));

    void Destroy() => ExternalServiceRequestShape.ReadEnvironment = _original;

    [Fact] void should_fail() => _error.ShouldBeOfExactType<ExternalServiceCallFailed>();
    [Fact] void should_name_the_variable() => _error.Message.ShouldContain("CHRONICLE_SPEC_MEMBER_SECRET");
    [Fact] void should_send_nothing() => _request.ShouldBeNull();
}
