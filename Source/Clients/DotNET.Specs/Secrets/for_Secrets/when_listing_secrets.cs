// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Secrets;
using Cratis.Chronicle.Secrets;

namespace Cratis.Chronicle.Specs.Secrets.for_Secrets;

public class when_listing_secrets : given.a_secrets_client
{
    SecretDescription[] _result;

    async Task Because()
    {
        _service.AllSecrets(Arg.Any<AllSecretsRequest>()).Returns(Task.FromResult(new QueryResult<IEnumerable<SecretInformationResponse>>
        {
            Data =
            [
                new() { Name = "shared", Scope = Cratis.Chronicle.Contracts.Secrets.SecretScope.Global },
                new() { Name = "tenant-key", Scope = Cratis.Chronicle.Contracts.Secrets.SecretScope.Namespace, EventStore = "orders", Namespace = "tenant-a" }
            ]
        }));
        _result = [.. await _secrets.List()];
    }

    [Fact] void should_list_for_the_event_store() => _service.Received(1).AllSecrets(Arg.Is<AllSecretsRequest>(_ => _.EventStore == "orders"));
    [Fact] void should_map_the_scope() => _result.Select(_ => _.Scope).ShouldEqual([Chronicle.Secrets.SecretStoreScope.Global, Chronicle.Secrets.SecretStoreScope.Namespace]);
    [Fact] void should_map_the_namespace() => _result[1].Namespace.ShouldEqual("tenant-a");
    [Fact] void should_only_describe_a_secret_by_name_scope_and_time() => typeof(SecretDescription).GetProperties().Select(_ => _.Name).Where(_ => _ != "EqualityContract").ShouldContainOnly("Name", "Scope", "Namespace", "Modified");
}
