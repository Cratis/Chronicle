// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces.for_NamespaceLifecycleDocument;

public class when_round_tripping_a_resumed_removal : Specification
{
    readonly DateTimeOffset _now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    NamespaceLifecycle _resumed;
    NamespaceLifecycle _copy;
    NamespaceLifecycle _withoutBoundary;
    NamespaceLifecycle _withoutWatermark;

    void Establish() => _resumed = NamespaceLifecycle.Open("Tenant", NamespaceIncarnationId.New(), _now).BeginRemoval(Guid.NewGuid(), _now) with
    {
        TotalAttempts = NamespaceLifecycle.MaximumAttempts,
        BudgetStartAttempts = NamespaceLifecycle.MaximumAttempts,
        ReactionsSettleThrough = 42
    };

    void Because()
    {
        var document = NamespaceLifecycleDocument.Encode(_resumed);
        _copy = NamespaceLifecycleDocument.Decode(document);
        document.Remove("budgetStartAttempts");
        _withoutBoundary = NamespaceLifecycleDocument.Decode(document);
        document.Remove("reactionsSettleThrough");
        _withoutWatermark = NamespaceLifecycleDocument.Decode(document);
    }

    [Fact] void should_keep_the_budget_the_operator_granted() => _copy.BeginAttempt(_now).Status.ShouldEqual(NamespaceLifecycleStatus.Closing);
    [Fact] void should_keep_the_whole_record() => _copy.ShouldEqual(_resumed);
    [Fact] void should_read_a_record_without_a_boundary_as_still_on_its_first_budget() => _withoutBoundary.BudgetStartAttempts.ShouldEqual(0);
    [Fact] void should_read_an_older_record_without_a_settlement_watermark() => _withoutWatermark.ReactionsSettleThrough.ShouldBeNull();
}
