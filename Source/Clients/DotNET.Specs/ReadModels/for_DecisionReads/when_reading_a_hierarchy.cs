// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.Sequences;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.ReadModels.for_DecisionReads;

[PerFactSpecificationLifecycle]
public class when_reading_a_hierarchy : given.a_decision_reader
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_watch_exactly_the_types_contributing_at_every_level(bool childOnly)
    {
        var details = new ChildrenDefinition();
        details.From[new() { Id = "details-set" }] = new();
        var note = new ChildrenDefinition();
        note.From[new() { Id = "note-set" }] = new();
        note.RemovedWith[new() { Id = "note-cleared" }] = new();
        details.Nested["note"] = note;
        string[] expected = ["details-set", "note-set", "note-cleared", "created"];
        if (childOnly)
        {
            _definition.From.Clear();
            var lines = new ChildrenDefinition { IdentifiedBy = "id" };
            lines.From[new() { Id = "line-added" }] = new() { Key = "lineId" };
            lines.RemovedWith[new() { Id = "line-removed" }] = new() { Key = "lineId", ParentKey = "$eventSourceId" };
            lines.Nested["details"] = details;
            _definition.Children["lines"] = lines;
            expected = ["details-set", "note-set", "note-cleared", "line-added", "line-removed"];
        }
        else
        {
            _definition.Nested["details"] = details;
        }

        var read = await _reader.GetDetached<Model>("source");

        ((IDecisionRead)read).Scope.EventTypes!.Select(type => type.Id.Value).Order(StringComparer.Ordinal).ShouldEqual(expected.Order(StringComparer.Ordinal));
        var probe = _sequences.ReceivedCalls().Select(call => call.GetArguments().FirstOrDefault())
            .OfType<TailSequenceNumberRequest>().Single(request => request.EventSourceId is not null);
        probe.EventSourceId.ShouldEqual("source");
    }

    [Theory]
    [InlineData("type")]
    [InlineData("key")]
    [InlineData("parent key")]
    [InlineData("path")]
    [InlineData("identified by")]
    public async Task should_refuse_when_the_listed_kernel_hierarchy_differs(string difference)
    {
        _definition.From.Clear();
        _definition.Children["lines"] = Child();
        var other = Child(
            difference == "type" ? "other" : "line-added",
            difference == "key" ? "otherId" : "lineId",
            difference == "parent key" ? "rootId" : null,
            difference == "identified by" ? "other" : "id");
        var kernel = new ProjectionDefinition
        {
            Identifier = _definition.Identifier, EventSequenceId = _definition.EventSequenceId, ReadModel = _definition.ReadModel,
            Children = new Dictionary<string, ChildrenDefinition> { [difference == "path" ? "other" : "lines"] = other }
        };
        _projectionService.GetAllDefinitions(Arg.Any<GetAllDefinitionsRequest>(), Arg.Any<CallContext>()).Returns(new[] { kernel }.AsEnumerable());

        var error = await Catch.Exception(() => _reader.GetDetached<Model>("source"));

        ((DecisionReadRefused)error).Reason.ShouldEqual(DecisionReadRefusalReason.DefinitionMismatch);
        _folds.ShouldEqual(0);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task should_refuse_before_folding_without_a_known_capability(bool known, bool advertised)
    {
        _definition.From.Clear();
        _definition.Children["lines"] = Child();
        _capabilities.CapabilitiesAreKnown.Returns(known);
        _capabilities.Capabilities.Returns(advertised ? new[] { KernelCapabilities.HierarchicalDecisionReads } : Array.Empty<string>());

        var error = await Catch.Exception(() => _reader.GetDetached<Model>("source"));

        ((DecisionReadRefused)error).Reason.ShouldEqual(DecisionReadRefusalReason.Hierarchy);
        _folds.ShouldEqual(0);
    }

    static ChildrenDefinition Child(string type = "line-added", string key = "lineId", string? parentKey = null, string identifiedBy = "id") => new()
    {
        IdentifiedBy = identifiedBy,
        From = new Dictionary<Contracts.Events.EventType, FromDefinition> { [new() { Id = type }] = new() { Key = key, ParentKey = parentKey } }
    };
}
