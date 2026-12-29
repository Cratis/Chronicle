// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine.for_GrpcCaptureSourceReader.when_reading;

public class a_service_whose_descriptor_the_client_changed : given.a_spectrum_that_has_no_reflection
{
    IEnumerable<JsonObject> _before;
    IEnumerable<JsonObject> _after;

    async Task Because()
    {
        _before = await _reader.Read(_eventStore, Spectrum(new GrpcSchema(GrpcSchemaSource.Descriptor, GrpcDescriptorSets.Vessels(true))), "spectrum.Resolver/FindVessels");
        _after = await _reader.Read(_eventStore, Spectrum(new GrpcSchema(GrpcSchemaSource.Descriptor, GrpcDescriptorSets.Vessels(true, nameField: "vessel_name"))), "spectrum.Resolver/FindVessels");
    }

    [Fact] void should_have_read_it_as_first_described() => _before.Single().ContainsKey("name").ShouldBeTrue();
    [Fact] void should_read_it_as_the_client_now_describes_it() => _after.Single()["vessel_name"]!.GetValue<string>().ShouldEqual("Ocean Voyager");
    [Fact] void should_not_keep_the_old_description() => _after.Single().ContainsKey("name").ShouldBeFalse();
}
