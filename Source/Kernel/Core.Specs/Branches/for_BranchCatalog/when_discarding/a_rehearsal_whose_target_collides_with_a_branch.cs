// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal_whose_target_collides_with_a_branch : given.a_rehearsal_to_discard
{
    Exception? _error;

    protected override RehearsalName Rehearsal => BranchSuffix.For((BranchId)"run-1").Value;

    async Task Establish()
    {
        _readModels.GetAllWithoutProvisioning().Returns([ReadModel("orders"), ReadModel("orders~main")]);
        await StartSimulation();
    }

    async Task Because() => _error = await Catch.Exception(() => Discard());

    [Fact] void should_refuse_to_discard() => _error.ShouldBeOfExactType<RehearsalDiscardTargetCollision>();
    [Fact] void should_keep_the_namespace() => _namespaceExists.ShouldBeTrue();
    [Fact] void should_record_no_discard() => _appended.OfType<RehearsalDiscarded>().ShouldBeEmpty();
}
