// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Setup.Serialization;
using Cratis.Json;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberContext;

public class when_serializing_a_handling_budget : Specification
{
    [Theory]
    [InlineData(2500)]
    [InlineData(null)]
    public void should_preserve_the_handling_budget(int? budgetMilliseconds)
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new TypeWithObjectPropertiesJsonConverterFactory<ObserverSubscriberContextJsonConverter, ObserverSubscriberContext>());
        TimeSpan? budget = budgetMilliseconds is { } milliseconds ? TimeSpan.FromMilliseconds(milliseconds) : null;
        var context = new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "A" }) { HandlingBudget = budget };

        var result = JsonSerializer.Deserialize<ObserverSubscriberContext>(JsonSerializer.Serialize(context, options), options)!;

        result.HandlingBudget.ShouldEqual(budget);
    }
}
