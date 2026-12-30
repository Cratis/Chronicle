// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// The obligation is stored before the definitions. Judged in between, it would look like nothing had changed.
/// </summary>
public class and_a_registration_is_in_progress : given.an_event_store_that_can_owe_rebuilds
{
    readonly TaskCompletionSource<IReadOnlyCollection<ConstraintReindexObligationId>> _registration = new();
    ConstraintReindexReconciler _waiting;
    int _owedMeanwhile;

    async Task Establish()
    {
        var former = Unique("UniqueEmail", "UserRegistered");
        await _definitions.SaveDefinition(former);
        await _obligations.Save(new(ConstraintReindexObligationId.New(), [former.Name], [former], [], _time.Now));
        var constraints = Substitute.For<IConstraints>();
        constraints.GetOwedReindexes().Returns(_registration.Task);
        _waiting = await CreateReconciler(constraints);
    }

    async Task Because()
    {
        var pass = _waiting.Reconcile();
        _owedMeanwhile = (await Owed()).Count;
        await _definitions.SaveDefinition(Unique("UniqueEmail", "UserRegistered", "EmailChanged"));
        _registration.SetResult([.. (await Owed()).Select(_ => _.Id)]);
        await pass;
    }

    [Fact] void should_keep_the_obligation_meanwhile() => _owedMeanwhile.ShouldEqual(1);
    [Fact] void should_rebuild_for_the_definition_the_registration_stored() => StartedNames.ShouldContainOnly("UniqueEmail");
}
