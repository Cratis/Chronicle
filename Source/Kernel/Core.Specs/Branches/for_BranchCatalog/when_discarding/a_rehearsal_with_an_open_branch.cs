// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal_with_an_open_branch : given.a_rehearsal_to_discard
{
    Exception? _error;

    async Task Establish() => await StartSimulation(_scope.Rehearsal!);

    async Task Because() => _error = await Catch.Exception(() => Discard());

    [Fact] void should_refuse_to_discard() => _error.ShouldBeOfExactType<RehearsalInUse>();
    [Fact] void should_keep_the_storage() => _namespaceExists.ShouldBeTrue();
    [Fact] void should_record_no_discard() => _appended.OfType<RehearsalDiscarded>().ShouldBeEmpty();
}
