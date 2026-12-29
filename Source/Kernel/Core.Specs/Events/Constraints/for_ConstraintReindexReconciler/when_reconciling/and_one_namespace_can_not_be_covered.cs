// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.when_reconciling;

/// <summary>
/// The rebuild of a namespace can end long before the last one is started, and must not be repeated until then.
/// </summary>
public class and_one_namespace_can_not_be_covered : given.an_event_store_that_can_owe_rebuilds
{
    string[] _startedWhileFailing;

    protected override IReadOnlyList<string> Namespaces => [First, Second];

    async Task Establish()
    {
        _namespaceStorages[Second].HasData().Returns(Task.FromException<bool>(new InvalidOperationException()));
        await _constraints.Register([Unique("UniqueEmail", "UserRegistered")]);
        EndJobs();
        await _reconciler.Reconcile();
        _startedWhileFailing = [.. _started.Select(_ => _.Namespace)];
        _namespaceStorages[Second].HasData().Returns(true);
    }

    async Task Because() => await _reconciler.Reconcile();

    [Fact] void should_rebuild_the_other_namespace_once() => _startedWhileFailing.ShouldContainOnly(First);
    [Fact] void should_rebuild_the_failing_namespace_once_it_can() => _started.Select(_ => _.Namespace).ShouldContainOnly(First, Second);
    [Fact] async Task should_owe_nothing() => (await Owed()).ShouldBeEmpty();
}
