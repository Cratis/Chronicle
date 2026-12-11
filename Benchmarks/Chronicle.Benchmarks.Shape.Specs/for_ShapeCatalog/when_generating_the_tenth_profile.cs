// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Chronicle.Contracts.Events;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeCatalog;

public partial class when_generating_the_tenth_profile(ITestOutputHelper output) : Specification
{
    ShapeProfile _profile = null!;
    ShapeCatalog _catalog = null!;
    EventTypeRegistration[] _registrations = null!;
    string[][] _identifiers = null!;
    string[] _readModelTargets = null!;

    void Establish() => _profile = ShapeProfiles.Load(ShapeProfiles.Tenth);

    void Because()
    {
        _catalog = ShapeCatalog.Generate(_profile);
        _registrations = _catalog.EventTypeRegistrations("synthetic").ToArray();
        _identifiers =
        [
            [.. _catalog.EventTypes.Select(type => type.Id)],
            [.. _catalog.EventSourceTypes.Select(group => group.Name)],
            [.. _catalog.Constraints.Select(constraint => constraint.Name)],
            [.. _catalog.Reactors.Select(reactor => reactor.Identifier)],
            [.. _catalog.Reducers.Select(reducer => reducer.Identifier)],
            [.. _catalog.Projections.Select(projection => projection.Identifier)],
            [.. _catalog.ReadModels.Select(model => model.Identifier)]
        ];
        _readModelTargets = [.. _catalog.Projections.Select(projection => projection.ReadModel), .. _catalog.Reducers.Select(reducer => reducer.ReadModel)];
        output.WriteLine($"profile={_profile.Name} hash={_profile.Hash} catalogDigest={_catalog.Digest}");
    }

    [Fact] void should_have_180_event_types() => _catalog.EventTypes.Length.ShouldEqual(180);
    [Fact] void should_have_8_constraints() => _catalog.Constraints.Length.ShouldEqual(8);
    [Fact] void should_have_27_reactors() => _catalog.Reactors.Length.ShouldEqual(27);
    [Fact] void should_have_17_reducers() => _catalog.Reducers.Length.ShouldEqual(17);
    [Fact] void should_have_45_projections() => _catalog.Projections.Length.ShouldEqual(45);
    [Fact] void should_have_62_read_models() => _catalog.ReadModels.Length.ShouldEqual(62);
    [Fact] void should_count_1246_observers_across_namespaces() => _catalog.TotalObservers.ShouldEqual(1246);
    [Fact] void should_keep_identifiers_unique_within_each_kind() => _identifiers.All(ids => ids.Distinct(StringComparer.Ordinal).Count() == ids.Length).ShouldBeTrue();
    [Fact] void should_name_every_identifier_synthetically() => _identifiers.SelectMany(ids => ids).All(SyntheticIdentifier.IsMatch).ShouldBeTrue();
    [Fact] void should_emit_one_registration_per_event_type() => _registrations.Select(registration => registration.Type.Id).SequenceEqual(_catalog.EventTypes.Select(type => type.Id)).ShouldBeTrue();

    [Fact]
    void should_give_every_projection_and_reducer_one_generated_read_model() => _readModelTargets
        .Order(StringComparer.Ordinal)
        .SequenceEqual(_catalog.ReadModels.Select(model => model.Identifier).Order(StringComparer.Ordinal))
        .ShouldBeTrue();

    [GeneratedRegex(@"^(event-type|event-source-type|read-model|projection|reactor|reducer|constraint)-\d{4}$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking)]
    private static partial Regex SyntheticIdentifier { get; }
}
