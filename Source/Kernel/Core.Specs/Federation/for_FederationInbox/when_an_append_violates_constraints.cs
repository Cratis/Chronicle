// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Federation.for_FederationInbox;

public class when_an_append_violates_constraints : Specification
{
    const string EventTypeId = "order-created";
    const string SchemaMessage = "Property 'Region' is required.";
    const string PrivateValue = "private-order-number";

    FederationInbox _inbox = null!;
    FederationBindingState _binding = null!;
    FederatedEvent _event = null!;
    string? _failure;

    void Establish()
    {
        _binding = new("binding", "logical-source", "https://producer.example:35100", string.Empty, "client", "remote", "Default", "local", "Default", FederationOrigin.Runtime);
        _event = given.FakePull.Event(1, $"{EventTypeId}+1").ToCore() with { Content = $$"""{"orderNumber":"{{PrivateValue}}"}""" };

        var result = AppendResult.Failed(CorrelationId.New(),
        [
            new ConstraintViolation(EventTypeId, 1UL, ConstraintType.Schema, "SchemaValidation", SchemaMessage, new ConstraintViolationDetails()),
            new ConstraintViolation(EventTypeId, 1UL, ConstraintType.Unique, "OrderNumber", $"Order number '{PrivateValue}' already exists.", new ConstraintViolationDetails())
        ]);
        var sequence = Substitute.For<IEventSequence>();
        sequence.Append(default!, default!, default!, default!, default!, default!, default!, default!, default!, default!, default!, default, default)
            .ReturnsForAnyArgs(result);

        var grains = Substitute.For<IGrainFactory>();
        grains.GetGrain<IEventSequence>(Arg.Any<string>()).Returns(sequence);
        var casing = Substitute.For<INamespaceCasing>();
        casing.Canonicalize("local", "Default").Returns((EventStoreNamespaceName)"Default");
        _inbox = new(grains, Substitute.For<IStorage>(), casing);
    }

    async Task Because() => _failure = await _inbox.Append(_binding, _binding.RemoteEventStore, _event);

    [Fact] void should_identify_the_failed_event_type() => _failure!.ShouldContain($"constraint violation for event type '{EventTypeId}'");
    [Fact] void should_include_the_schema_constraint_and_message() => _failure!.ShouldContain($"Schema 'SchemaValidation' ({SchemaMessage})");
    [Fact] void should_include_the_unique_constraint() => _failure!.ShouldContain("Unique 'OrderNumber'");
    [Fact] void should_not_expose_the_offending_value() => _failure!.ShouldNotContain(PrivateValue);
}
