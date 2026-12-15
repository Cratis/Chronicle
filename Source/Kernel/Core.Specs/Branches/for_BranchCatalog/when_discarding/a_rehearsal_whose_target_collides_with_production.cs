// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal_whose_target_collides_with_production : given.a_rehearsal_to_discard
{
    Exception? _error;

    void Establish() => _readModels.GetAllWithoutProvisioning().Returns([ReadModel("orders"), ReadModel("orders~staging")]);

    async Task Because() => _error = await Catch.Exception(() => Discard());

    [Fact] void should_refuse_to_discard() => _error.ShouldBeOfExactType<RehearsalDiscardTargetCollision>();
    [Fact] void should_keep_the_production_container() => _containers.ShouldContain("orders~staging");
    [Fact] void should_keep_the_namespace() => _namespaceExists.ShouldBeTrue();
}
