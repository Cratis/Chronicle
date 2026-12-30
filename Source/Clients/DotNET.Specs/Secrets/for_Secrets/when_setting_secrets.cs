// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Secrets;
using SecretScope = Cratis.Chronicle.Secrets.SecretScope;

namespace Cratis.Chronicle.Specs.Secrets.for_Secrets;

public class when_setting_secrets : given.a_secrets_client
{
    async Task Because()
    {
        await _secrets.Set("event-store-secret", Value);
        await _secrets.Set("namespace-secret", Value, SecretScope.Namespace);
        await _secrets.Set("global-secret", Value, SecretScope.Global);
    }

    [Fact] void should_set_an_event_store_secret_for_the_event_store_without_a_namespace() => _service.Received(1).SetSecret(Arg.Is<SetSecretRequest>(_ => _.EventStore == "orders" && _.Namespace == string.Empty && _.Name == "event-store-secret" && _.Value == Value));
    [Fact] void should_set_a_namespace_secret_for_the_namespace_of_the_event_store() => _service.Received(1).SetSecret(Arg.Is<SetSecretRequest>(_ => _.EventStore == "orders" && _.Namespace == "tenant-a" && _.Name == "namespace-secret"));
    [Fact] void should_set_a_global_secret_with_the_global_command() => _service.Received(1).SetGlobalSecret(Arg.Is<SetGlobalSecretRequest>(_ => _.Name == "global-secret" && _.Value == Value));
    [Fact] void should_not_set_a_global_secret_for_an_event_store() => _service.DidNotReceive().SetSecret(Arg.Is<SetSecretRequest>(_ => _.Name == "global-secret"));
}
