// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Secrets;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_building_requests_with_secrets;

public class a_secret_that_is_not_stored : given.a_service_with_secrets
{
    Exception _error;
    Exception _missingInstanceSecret;

    async Task Because()
    {
        await _secrets.Set(SecretAddress.ForEventStore("crm", "orders-api-key"), HeaderSecretValue);
        _error = await Catch.Exception(() => _transport.Upsert("Put", "c-1", new JsonObject { ["Name"] = "Ada" }, _call, CancellationToken.None));
        await _secrets.Set(SecretAddress.ForEventStore("crm", "customer-c-1-token"), InstanceSecretValue);
        _missingInstanceSecret = await Catch.Exception(() => _transport.Upsert("Put", "c-1", new JsonObject { ["Name"] = "Ada" }, _call, CancellationToken.None));
    }

    [Fact] void should_fail_the_call() => _error.ShouldBeOfExactType<ExternalServiceCallFailed>();
    [Fact] void should_name_the_secret_that_is_missing() => _error.Message.ShouldContain("'customer-c-1-token'");
    [Fact] void should_name_the_operation() => _error.Message.ShouldContain("'Put'");
    [Fact] void should_not_contain_any_value() => _error.Message.ShouldNotContain(HeaderSecretValue);
    [Fact] void should_send_nothing() => _request.ShouldBeNull();
    [Fact] void should_name_the_other_secret_when_it_is_the_other_that_is_missing() => _missingInstanceSecret.Message.ShouldContain("'orders-client-secret'");
}
