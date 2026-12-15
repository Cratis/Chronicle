// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal_with_an_observer_start_in_progress : given.a_rehearsal_to_discard
{
    Exception? _error;

    async Task Establish() => await _catalog.TryAdmitRehearsalObserver(_scope.Rehearsal!, Guid.NewGuid());

    async Task Because() => _error = await Catch.Exception(() => Discard());

    [Fact] void should_refuse_to_discard() => _error.ShouldBeOfExactType<RehearsalInUse>();
    [Fact] void should_keep_the_namespace() => _namespaceExists.ShouldBeTrue();
}
