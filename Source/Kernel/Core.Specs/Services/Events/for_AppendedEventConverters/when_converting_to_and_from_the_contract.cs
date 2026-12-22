// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Services.Events.for_AppendedEventConverters;

public class when_converting_to_and_from_the_contract : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void should_keep_whether_history_was_withheld(bool withheld)
    {
        var @event = new AppendedEvent(EventContext.Empty, new ExpandoObject()) { HistoryWithheld = withheld };

        var contract = @event.ToContract(JsonSerializerOptions.Default);

        (contract.HistoryWithheld, contract.ToChronicle(JsonSerializerOptions.Default).HistoryWithheld).ShouldEqual((withheld, withheld));
    }
}
