// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class a_stored_environment_value : given.a_members_service
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _transport.Upsert("PutSecretMember", _key, new JsonObject { ["DisplayName"] = "Ada" }, _call, CancellationToken.None));

    [Fact] void should_fail_the_call_and_not_the_process() => _error.ShouldBeOfExactType<ExternalServiceCallFailed>();
    [Fact] void should_say_environment_values_are_no_longer_supported() => _error.Message.ShouldContain("no longer supported");
    [Fact] void should_send_nothing() => _request.ShouldBeNull();
}
