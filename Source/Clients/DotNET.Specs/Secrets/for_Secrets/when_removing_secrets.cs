// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Secrets;
using SecretScope = Cratis.Chronicle.Secrets.SecretScope;

namespace Cratis.Chronicle.Specs.Secrets.for_Secrets;

public class when_removing_secrets : given.a_secrets_client
{
    bool _eventStore;
    bool _global;

    async Task Because()
    {
        _eventStore = await _secrets.Remove("event-store-secret");
        _global = await _secrets.Remove("global-secret", SecretScope.Global);
    }

    [Fact] void should_remove_an_event_store_secret() => _service.Received(1).RemoveSecret(Arg.Is<RemoveSecretRequest>(_ => _.EventStore == "orders" && _.Namespace == string.Empty && _.Name == "event-store-secret"));
    [Fact] void should_remove_a_global_secret_with_the_global_command() => _service.Received(1).RemoveGlobalSecret(Arg.Is<RemoveGlobalSecretRequest>(_ => _.Name == "global-secret"));
    [Fact] void should_report_that_the_secret_existed() => _eventStore.ShouldBeTrue();
    [Fact] void should_report_that_the_secret_did_not_exist() => _global.ShouldBeFalse();
}
