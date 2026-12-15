// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal_with_running_observers : given.a_rehearsal_to_discard
{
    Exception? _error;

    void Establish() => _observers.GetAllWithoutProvisioning().Returns([new ObserverState { RunningState = ObserverRunningState.Replaying }]);

    async Task Because() => _error = await Catch.Exception(() => Discard());

    [Fact] void should_refuse_to_discard() => _error.ShouldBeOfExactType<RehearsalInUse>();
    [Fact] void should_keep_the_storage() => _namespaceExists.ShouldBeTrue();
    [Fact] void should_record_no_discard() => _appended.OfType<RehearsalDiscarded>().ShouldBeEmpty();
}
