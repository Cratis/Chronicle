// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;

namespace Cratis.Chronicle.Storage.Events.Constraints;

/// <summary>
/// Verifies the same constraint reindex obligation storage contract against each provider.
/// </summary>
/// <remarks>
/// The event store storage of the provider is opened, because one that does not expose the obligations silently keeps nothing.
/// </remarks>
public abstract class ConstraintReindexObligationStorageContract : Specification
{
    static readonly DateTimeOffset _created = new(2026, 12, 25, 10, 30, 15, TimeSpan.Zero);
    static readonly ConstraintIndexTarget _logTarget = new("tenant-a", EventSequenceId.Log, "email");
    static readonly ConstraintIndexTarget _outboxTarget = new("tenant-b", EventSequenceId.Outbox, "name");
    static readonly IConstraintDefinition[] _previous =
    [
        new UniqueConstraintDefinition("email", [new("Registered", ["Email", "Country"])], ["Removed"], true, new("Person", "Contact", "Yearly"))
        {
            Mode = UniqueConstraintMode.PerValue,
            RemovalEventDefinitions = [new("Released", ["OldEmail", "Country"])],
            EventSequences = [EventSequenceId.Outbox, EventSequenceId.Log]
        },
        new UniqueEventTypeConstraintDefinition("once", ["Erased"]),
        new ClosesStreamConstraintDefinition("closing", ["Closed"], ClosedStreamDimensions.EventSourceId, ["Reopened"], "period")
    ];

    readonly ConstraintReindexObligationId _replaced = ConstraintReindexObligationId.New();
    readonly ConstraintReindexObligationId _removed = ConstraintReindexObligationId.New();
    IReadOnlyCollection<ConstraintReindexObligation> _beforeAnything;
    IReadOnlyCollection<ConstraintReindexObligation> _saved;
    IReadOnlyCollection<ConstraintReindexObligation> _afterReplacing;
    IReadOnlyCollection<ConstraintReindexObligation> _afterRemoving;

    ConstraintReindexObligation Saved => _saved.Single(_ => _.Id == _replaced);
    ConstraintReindexObligation Replaced => _afterReplacing.Single(_ => _.Id == _replaced);

    /// <summary>
    /// Opens another event store storage over the same event-store database.
    /// </summary>
    /// <returns>The event store storage.</returns>
    protected abstract IEventStoreStorage OpenEventStore();

    async Task Because()
    {
        var storage = OpenEventStore().ConstraintReindexObligations;
        _beforeAnything = await storage.GetAll();
        await storage.Save(new(_replaced, ["email", "name"], _previous, [_logTarget], _created));
        await storage.Save(new(_removed, ["name"], [], [], _created));
        _saved = await OpenEventStore().ConstraintReindexObligations.GetAll();

        await OpenEventStore().ConstraintReindexObligations.Save(new(_replaced, ["name"], [], [_logTarget, _outboxTarget], _created));
        _afterReplacing = await storage.GetAll();

        await OpenEventStore().ConstraintReindexObligations.Remove(_removed);
        await storage.Remove(ConstraintReindexObligationId.New());
        _afterRemoving = await storage.GetAll();
    }

    [Fact] public void should_start_empty() => _beforeAnything.ShouldBeEmpty();
    [Fact] public void should_keep_every_obligation() => _saved.Select(_ => _.Id).ShouldContainOnly(_replaced, _removed);
    [Fact] public void should_keep_the_names() => Saved.Constraints.ShouldContainOnly(new ConstraintName("email"), new ConstraintName("name"));
    [Fact] public void should_keep_the_previous_definitions() => Saved.Previous.Select(ConstraintDefinitionComparison.ComputeRevision).ShouldContainOnly(_previous.Select(ConstraintDefinitionComparison.ComputeRevision).ToArray());
    [Fact] public void should_keep_the_covered_indexes() => Saved.Covered.ShouldContainOnly(_logTarget);
    [Fact] public void should_keep_when_it_was_created() => Saved.Created.ShouldEqual(_created);
    [Fact] public void should_keep_an_obligation_without_previous_definitions() => _saved.Single(_ => _.Id == _removed).Previous.ShouldBeEmpty();
    [Fact] public void should_replace_the_names() => Replaced.Constraints.ShouldContainOnly(new ConstraintName("name"));
    [Fact] public void should_replace_the_previous_definitions() => Replaced.Previous.ShouldBeEmpty();
    [Fact] public void should_replace_the_covered_indexes() => Replaced.Covered.ShouldContainOnly(_logTarget, _outboxTarget);
    [Fact] public void should_not_add_an_obligation_when_replacing() => _afterReplacing.Count.ShouldEqual(2);
    [Fact] public void should_remove_only_the_given_obligation() => _afterRemoving.Select(_ => _.Id).ShouldContainOnly(_replaced);
}
