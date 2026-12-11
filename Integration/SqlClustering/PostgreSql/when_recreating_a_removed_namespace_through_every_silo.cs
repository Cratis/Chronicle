// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.SqlClustering.PostgreSql;

[Collection(nameof(NamespaceRecreationCollection))]
public class when_recreating_a_removed_namespace_through_every_silo() : SqlClusterNamespaceRecreation(true)
{
    [Fact] public void should_start_the_recreated_namespace_empty_and_use_it_through_every_silo() => VerifyEveryRoundRecreatedTheNamespaceThroughAnotherSilo();
}
