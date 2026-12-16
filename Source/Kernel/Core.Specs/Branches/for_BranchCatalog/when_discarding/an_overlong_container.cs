// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class an_overlong_container : given.a_rehearsal_to_discard
{
    Exception? _error;

    void Establish() => _readModels.GetAllWithoutProvisioning().Returns([ReadModel(new string('é', 30))]);

    async Task Because() => _error = await Catch.Exception(() => Discard());

    [Fact] void should_refuse_if_a_provider_could_truncate_the_suffix() => _error.ShouldBeOfExactType<UnsafeRehearsalDiscardTarget>();
    [Fact] void should_keep_the_namespace() => _namespaceExists.ShouldBeTrue();
    [Fact] void should_record_no_discard() => _appended.OfType<RehearsalDiscarded>().ShouldBeEmpty();
}
