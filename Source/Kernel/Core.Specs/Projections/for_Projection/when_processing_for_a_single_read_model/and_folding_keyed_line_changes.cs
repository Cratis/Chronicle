// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Projections.for_Projection.when_processing_for_a_single_read_model;

public class and_folding_keyed_line_changes : given.an_order_projection_grain_with_lines_joined_to_products
{
    IDictionary<string, object?> _unmemoized;
    IDictionary<string, object?> _folded;
    IDictionary<string, object?> _nextFold;

    async Task Because()
    {
        var events = new[]
        {
            WithSubject(await OrderPlaced("Ada"), "customer"),
            WithSubject(await ItemAddedToOrder(Kettle, 1), "line-owner"),
            WithSubject(await ItemAddedToOrder(Mug, 2), "line-owner"),
            WithSubject(await ItemQuantityAdjusted(Kettle, 3), "line-owner"),
            WithSubject(await ItemRemovedFromOrder(Mug), "line-owner")
        };
        var ns = EventStoreNamespaceName.Default;
        _unmemoized = await _grain.ProcessForSingleReadModel(ns, new ExpandoObject(), events);
        _folded = (await _grain.FoldForSingleReadModel(ns, SingleReadModelProjectionState.Empty, events)).Model;
        _nextFold = (await _grain.FoldForSingleReadModel(ns, SingleReadModelProjectionState.Empty, events)).Model;
    }

    [Fact] void should_match_the_unmemoized_root() => _folded["CustomerName"].ShouldEqual(_unmemoized["CustomerName"]);

    [Fact] void should_keep_the_updated_line_and_remove_the_other_one() =>
        LineValues(_folded).ShouldEqual(LineValues(_unmemoized));

    [Fact] void should_keep_the_expected_key_and_quantity() => LineValues(_folded).ShouldEqual((Kettle, "3"));

    [Fact] void should_preserve_subject_lineage() => SubjectForLines(_folded).ShouldEqual(SubjectForLines(_unmemoized));

    [Fact] void should_produce_the_same_values_in_the_next_fold() => LineValues(_nextFold).ShouldEqual(LineValues(_unmemoized));

    static (string? Product, string? Quantity) LineValues(IDictionary<string, object?> model)
    {
        var line = LinesOf(model).Single();
        return (line["ProductId"]?.ToString(), line["Quantity"]?.ToString());
    }

    static string SubjectForLines(IDictionary<string, object?> model) => ReadModelSubjects.From(model[WellKnownProperties.Subjects])["Lines"];

    static AppendedEvent WithSubject(AppendedEvent @event, string subject) => @event with { Context = @event.Context with { Subject = (Subject)subject } };
}
