// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Setup.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Serialization;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationUnavailable;

public class when_crossing_the_orleans_codec : Specification
{
    static readonly string[] _absent = ["NamespaceIncarnationUnavailable", "NamespaceLifecycleNotFound"];
    static readonly string[] _unfenced = ["NamespaceIncarnationUnavailable", "NamespaceIncarnationFencingUnavailable"];

    Exception _absentLifecycle = null!;
    Exception _unavailableFencing = null!;
    Exception _unavailableFencingForAMarkerNamedStore = null!;

    async Task Because()
    {
        var services = new ServiceCollection();
        services.AddSerializer(_ => { });
        services.AddExceptionSerialization();
        await using var provider = services.BuildServiceProvider();
        var serializer = provider.GetRequiredService<Serializer>();
        _absentLifecycle = RoundTrip(serializer, NamespaceIncarnationUnavailable.ForAbsentLifecycle("store", "tenant"));
        _unavailableFencing = RoundTrip(serializer, new NamespaceIncarnationUnavailable("store"));
        _unavailableFencingForAMarkerNamedStore = RoundTrip(serializer, new NamespaceIncarnationUnavailable("[NamespaceLifecycleNotFound]"));
    }

    [Fact] void should_keep_the_existing_type_for_an_absent_lifecycle() => _absentLifecycle.ShouldBeOfExactType<NamespaceIncarnationUnavailable>();
    [Fact] void should_keep_the_absent_lifecycle_marker() => ((NamespaceIncarnationUnavailable)_absentLifecycle).IsLifecycleNotFound.ShouldBeTrue();
    [Fact] void should_emit_both_codes_for_an_absent_lifecycle() => NamespaceExceptionCodes.CodesFor(_absentLifecycle).ToArray().ShouldEqual(_absent);
    [Fact] void should_keep_the_existing_type_for_unavailable_fencing() => _unavailableFencing.ShouldBeOfExactType<NamespaceIncarnationUnavailable>();
    [Fact] void should_not_mark_unavailable_fencing_as_absent() => ((NamespaceIncarnationUnavailable)_unavailableFencing).IsLifecycleNotFound.ShouldBeFalse();
    [Fact] void should_emit_the_fencing_codes_for_unavailable_fencing() => NamespaceExceptionCodes.CodesFor(_unavailableFencing).ToArray().ShouldEqual(_unfenced);
    [Fact] void should_not_let_an_event_store_name_forge_the_absent_lifecycle_marker() => NamespaceExceptionCodes.CodesFor(_unavailableFencingForAMarkerNamedStore).ToArray().ShouldEqual(_unfenced);

    static Exception RoundTrip(Serializer serializer, Exception failure) => serializer.Deserialize<Exception>(serializer.SerializeToArray<Exception>(failure))!;
}
