// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_delivery;

public class and_the_event_is_clean : given.an_event_for_delivery
{
    Task Because() => ReleaseForDelivery();

    [Fact] void should_release_the_content() => ((object)((dynamic)_result[0].Content).name).ShouldEqual("Ada");
    [Fact] void should_release_the_generations() => JsonNode.Parse(_result[0].GenerationalContent[1])!["name"]!.GetValue<string>().ShouldEqual("Ada");
    [Fact] void should_keep_the_hash() => _result[0].Context.Hash.ShouldEqual((EventHash)"hash");
    [Fact] void should_keep_the_generational_hashes() => _result[0].GenerationalHashes.Count.ShouldEqual(1);
    [Fact] void should_not_mark_history_as_withheld() => _result[0].HistoryWithheld.ShouldBeFalse();
}
