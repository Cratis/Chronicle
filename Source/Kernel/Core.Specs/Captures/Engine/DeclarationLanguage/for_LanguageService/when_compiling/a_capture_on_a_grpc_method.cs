// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.Engine.DeclarationLanguage.for_LanguageService.when_compiling;

public class a_capture_on_a_grpc_method : for_LanguageService.given.a_language_service
{
    const string Declaration = """
        capture TimeSeries
          source api
            api Spectrum
            route prism.spectrum.grpc.Resolver/FindParametersStream
            poll 5m
          key time_series_id
          append time-series-discovered
            when added
            name = $.maker_name
        """;

    CaptureDefinition _result;

    void Because() => _result = Compile(Declaration);

    [Fact] void should_have_the_method_as_the_route() => _result.Source.Route.ShouldEqual("prism.spectrum.grpc.Resolver/FindParametersStream");
    [Fact] void should_have_the_service() => _result.Source.Api.ShouldEqual("Spectrum");
    [Fact] void should_be_an_api_source() => _result.Source.Type.ShouldEqual(SourceType.Api);
}
