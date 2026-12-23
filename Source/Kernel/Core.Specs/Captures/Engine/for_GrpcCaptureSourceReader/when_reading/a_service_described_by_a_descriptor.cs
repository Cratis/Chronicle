// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine.for_GrpcCaptureSourceReader.when_reading;

public class a_service_described_by_a_descriptor : given.a_spectrum_that_has_no_reflection
{
    IEnumerable<JsonObject> _result;

    async Task Because() => _result = await _reader.Read(
        _eventStore,
        Spectrum(new GrpcSchema(GrpcSchemaSource.Descriptor, GrpcDescriptorSets.Vessels(includeWellKnownTypes: true))),
        "spectrum.Resolver/FindVessels");

    [Fact] void should_read_the_vessel() => _result.Single()["imo"]!.GetValue<string>().ShouldEqual("9074729");
    [Fact] void should_name_the_fields_as_the_descriptor_does() => _result.Single()["name"]!.GetValue<string>().ShouldEqual("Ocean Voyager");
    [Fact] void should_only_call_the_method() => _paths.ShouldEqual(["/spectrum.Resolver/FindVessels"]);
}
