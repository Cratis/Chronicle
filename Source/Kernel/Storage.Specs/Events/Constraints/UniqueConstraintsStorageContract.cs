// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Events.Constraints;

namespace Cratis.Chronicle.Storage.Events.Constraints;

/// <summary>
/// Defines which sequence number a unique claim reports across storage providers.
/// </summary>
[PerFactSpecificationLifecycle]
public abstract class UniqueConstraintsStorageContract : Specification
{
    const string Property = "Value";
    static readonly EventType _claimed = new("claimed", 1);
    static readonly EventType _released = new("released", 1);
    static readonly UniqueConstraintDefinition _definition = new("sequence", [new(_claimed.Id, [Property])]) { RemovedWith = [_released.Id] };
    static readonly EventSourceId _owner = "owner";
    static readonly EventSourceId _other = "other";
    static readonly UniqueConstraintValue _value = "$value";
    static readonly UniqueConstraintValue _away = "away";
    IUniqueConstraintsStorage _storage;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_first_event_until_the_claim_is_released(bool batch)
    {
        await Apply(batch, Save(10, _value));
        await ShouldReport(batch, _value, 10);

        await Apply(batch, Save(11, _value));
        await ShouldReport(batch, _value, 10);

        await Apply(batch, new UniqueConstraintIndexChange(UniqueConstraintIndexChangeKind.Remove, _owner, 12, ""));
        await ShouldReport(batch, _value, EventSequenceNumber.Unavailable);

        await Apply(batch, Save(13, _value), Save(14, _value));
        await ShouldReport(batch, _value, 13);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_report_a_new_claim_when_a_source_moves_away_and_back(bool batch)
    {
        await Apply(batch, Save(10, _value));
        await Apply(batch, Save(11, _away), Save(12, _value), Save(13, _value));

        await ShouldReport(batch, _value, 12);
        await ShouldReport(batch, _away, EventSequenceNumber.Unavailable);
    }

    [Fact]
    public async Task should_rebuild_the_same_claims_as_live_appends()
    {
        var history = new[]
        {
            Event("refreshed", 10, "one"), Event("refreshed", 11, "one"),
            Event("moved", 12, "two"), Event("moved", 13, "away"), Event("moved", 14, "two"), Event("moved", 15, "two"),
            Event("released", 16, "three"), Event("released", 17), Event("released", 18, "three"), Event("released", 19, "three")
        };
        var validator = new UniqueConstraintValidator(_definition, _storage);
        foreach (var @event in history)
        {
            await ConstraintPersonalData.ContextFor(@event, @event.Content, [], [validator]).Update(@event.Context.SequenceNumber);
        }
        var live = await ReadRebuiltClaims();
        live.ShouldEqual<(bool, EventSequenceNumber)>((false, 10), (false, 14), (false, 18), (true, EventSequenceNumber.Unavailable));

        // A rebuild must clear stale claims, not just refresh the claims left by the live path.
        await _storage.Save("stale", _definition, 99, ValueOf("stale"));
        var seen = new HashSet<(EventSourceId EventSourceId, string ScopeKey)>();
        foreach (var @event in history)
        {
            await ReindexConstraintsStep.ReindexEvent(_definition, @event, @event.Content, seen, validator, _storage);
        }

        (await ReadRebuiltClaims()).ShouldEqual<(bool, EventSequenceNumber)>(live.ToArray());
    }

    protected abstract Task<IUniqueConstraintsStorage> CreateStorage();

    protected virtual Task DestroyStorage() => Task.CompletedTask;

    static AppendedEvent Event(EventSourceId source, EventSequenceNumber sequence, string? value = null)
    {
        var content = new ExpandoObject();
        if (value is not null)
        {
            ((IDictionary<string, object?>)content)[Property] = value;
        }
        var context = EventContext.From(
            EventStoreName.NotSet,
            EventStoreNamespaceName.NotSet,
            value is null ? _released : _claimed,
            EventSourceType.Default,
            source,
            EventStreamType.All,
            EventStreamId.Default,
            sequence,
            CorrelationId.NotSet);
        return new(context, content);
    }

    static UniqueConstraintValue ValueOf(string value) => new List<UniqueConstraintPropertyAndValue> { new(Property, value) }.GetValue();

    static UniqueConstraintIndexChange Save(EventSequenceNumber sequence, UniqueConstraintValue value) =>
        new(UniqueConstraintIndexChangeKind.Save, _owner, sequence, "", value);

    async Task Establish() => _storage = await CreateStorage();

    Task Destroy() => DestroyStorage();

    async Task Apply(bool batch, params UniqueConstraintIndexChange[] changes)
    {
        var refused = batch && _storage is IUniqueConstraintsBatchStorage batches
            ? await batches.ApplyChanges(_definition, changes)
            : await UniqueConstraintIndexChanges.ApplySequentially(_storage, _definition, changes);
        refused.ShouldBeEmpty();
    }

    async Task ShouldReport(bool batch, UniqueConstraintValue value, EventSequenceNumber expected)
    {
        var answers = await Check(batch, [new(_owner, value), new(_other, value)]);
        answers.ShouldEqual((true, expected), (expected == EventSequenceNumber.Unavailable, expected));
    }

    Task<IReadOnlyList<(bool IsAllowed, EventSequenceNumber SequenceNumber)>> ReadRebuiltClaims() =>
        Check(true, [new(_other, ValueOf("one")), new(_other, ValueOf("two")), new(_other, ValueOf("three")), new(_other, ValueOf("stale"))]);

    async Task<IReadOnlyList<(bool IsAllowed, EventSequenceNumber SequenceNumber)>> Check(bool batch, UniqueConstraintClaim[] claims)
    {
        if (batch && _storage is IUniqueConstraintsBatchStorage batches)
        {
            return await batches.IsAllowedMany(claims, _definition);
        }
        var answers = new List<(bool, EventSequenceNumber)>();
        foreach (var claim in claims)
        {
            answers.Add(await _storage.IsAllowed(claim.EventSourceId, _definition, claim.Value));
        }
        return answers;
    }
}
