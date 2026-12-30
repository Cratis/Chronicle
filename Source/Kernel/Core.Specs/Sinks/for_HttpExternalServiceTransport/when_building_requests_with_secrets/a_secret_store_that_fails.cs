// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_building_requests_with_secrets;

public class a_secret_store_that_fails : given.a_service_with_secrets
{
    Exception _error;

    async Task Because()
    {
        StoreTheSecrets();
        _secrets.FailWith = new InvalidOperationException("the backend said: " + HeaderSecretValue);
        _error = await Catch.Exception(() => _transport.Upsert("Put", "c-1", new JsonObject { ["Name"] = "Ada" }, _call, CancellationToken.None));
    }

    [Fact] void should_fail_the_call() => _error.ShouldBeOfExactType<ExternalServiceCallFailed>();
    [Fact] void should_name_the_secret() => _error.Message.ShouldContain("'orders-api-key'");
    [Fact] void should_not_put_what_the_backend_said_in_the_message() => _error.Message.ShouldNotContain(HeaderSecretValue);
    [Fact] void should_send_nothing() => _request.ShouldBeNull();
}
