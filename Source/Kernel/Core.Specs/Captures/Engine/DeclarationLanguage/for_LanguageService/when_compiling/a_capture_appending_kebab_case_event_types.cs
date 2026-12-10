// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.Engine.DeclarationLanguage.for_LanguageService.when_compiling;

public class a_capture_appending_kebab_case_event_types : for_LanguageService.given.a_language_service
{
    const string Declaration = """
        capture Vessels
          source api
            api VesselRegister
            route /vessels
            poll 1m
          key id
          append vessel-registered
            when added
            name = $.name
          append vessel-renamed
            when name
            name = $.name
        """;

    CaptureDefinition _result;

    void Because() => _result = Compile(Declaration);

    [Fact] void should_append_the_first_event_type_by_its_id() => _result.Appends[0].EventType.ShouldEqual("vessel-registered");
    [Fact] void should_append_the_second_event_type_by_its_id() => _result.Appends[1].EventType.ShouldEqual("vessel-renamed");
}
