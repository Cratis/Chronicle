// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;

namespace Cratis.Chronicle.Storage.Events.Constraints;

/// <summary>
/// Defines that a constraint definition has the same revision after it was stored and read back.
/// </summary>
/// <remarks>
/// A reindex is requested with the revision of the registered definition and compared with that of the stored one when it
/// ends. If they differed for the same definition, every rebuild would run twice.
/// </remarks>
[PerFactSpecificationLifecycle]
public abstract class ConstraintDefinitionRevisionContract : Specification
{
    static readonly Dictionary<string, IConstraintDefinition> _definitions = new()
    {
        ["unique, only required values"] = new UniqueConstraintDefinition("minimal", [new("Registered", ["Email"])]),
        ["unique, scope without dimensions"] = new UniqueConstraintDefinition("unscoped", [new("Registered", ["Email"])], [], false, ConstraintScope.None),
        ["unique, every value"] = new UniqueConstraintDefinition("full", [new("Registered", ["Email", "Country"]), new("Changed", ["NewEmail", "Country"])], ["Removed", "Erased"], true, new("Person", "Contact", "Yearly"))
        {
            Mode = UniqueConstraintMode.PerValue,
            RemovalEventDefinitions = [new("Released", ["OldEmail", "Country"])],
            EventSequences = [EventSequenceId.Outbox, EventSequenceId.Log]
        },
        ["unique, partial scope"] = new UniqueConstraintDefinition("partial-scope", [new("Registered", ["Email"])], ["Removed"], false, new(EventStreamType: "Contact")),
        ["unique event type, only required values"] = new UniqueEventTypeConstraintDefinition("once", ["Erased"]),
        ["unique event type, every value"] = new UniqueEventTypeConstraintDefinition("once-full", ["Erased", "Aliased"], ["Restored"], new("Person", "Contact", "Yearly")) { EventSequences = [EventSequenceId.Log] },
        ["closes stream, every value"] = new ClosesStreamConstraintDefinition("closing", ["Closed", "Cancelled"], ClosedStreamDimensions.EventSourceId | ClosedStreamDimensions.EventStreamId, ["Reopened"], "period") { EventSequences = [EventSequenceId.Log] },
        ["closes stream, only required values"] = new ClosesStreamConstraintDefinition("closing-minimal", ["Closed"], ClosedStreamDimensions.EventSourceId, [])
    };

    public static TheoryData<string> Definitions => [.. _definitions.Keys];

    [Theory]
    [MemberData(nameof(Definitions))]
    public void should_have_the_same_revision_after_a_round_trip(string definition)
    {
        var registered = _definitions[definition];
        ConstraintDefinitionComparison.ComputeRevision(StoreAndRead(registered)).ShouldEqual(ConstraintDefinitionComparison.ComputeRevision(registered));
    }

    /// <summary>
    /// Writes a definition in the stored form of the provider and reads it back.
    /// </summary>
    /// <param name="definition">The definition to store.</param>
    /// <returns>The definition that was read.</returns>
    protected abstract IConstraintDefinition StoreAndRead(IConstraintDefinition definition);
}
