// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Captures.Engine;

namespace Cratis.Chronicle.Captures.Engine.for_GrpcCaptureSourceReader.when_reading;

public class a_service_without_reflection_and_without_a_descriptor : given.a_spectrum_that_has_no_reflection
{
    Exception _result;

    async Task Because() => _result = await Catch.Exception(() => _reader.Read(_eventStore, Spectrum(null), "spectrum.Resolver/FindVessels"));

    [Fact] void should_fail_as_a_capture_source_failure() => _result.ShouldBeOfExactType<GrpcCaptureSourceFailed>();
    [Fact] void should_have_asked_the_server_for_its_reflection() => _paths.ShouldContain(_ => _.Contains("ServerReflection"));
}
