// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402 // Specification and its fixture-only event and model

using System.Text.Json.Serialization;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario;

public class when_projecting_a_template_with_an_optional_number : Specification
{
    [Theory]
    [InlineData(0, "Quantity: ")]
    [InlineData(12, "Quantity: 12")]
    async Task should_leave_a_missing_number_blank(int quantity, string expected)
    {
        var scenario = new ReadModelScenario<ReportedQuantity>();
        await scenario.Given.ForEventSource(EventSourceId.New()).Events(new QuantityReported(quantity));
        scenario.Instance!.Caption.ShouldEqual(expected);
    }
}

[EventType]
public record QuantityReported([property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Quantity);

[Passive]
[FromEvent<QuantityReported>]
public record ReportedQuantity(Guid Id, [property: SetFromTemplate<QuantityReported>("Quantity: ${Quantity}")] string Caption);
