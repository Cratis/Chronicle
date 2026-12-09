// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Expressions.ReadModelProperties;

public class when_resolving_existing_counter_expressions : Specification
{
    [Theory]
    [InlineData(WellKnownExpressions.Count, WellKnownExpressions.Count)]
    [InlineData(WellKnownExpressions.Increment, WellKnownExpressions.Increment)]
    [InlineData(WellKnownExpressions.Decrement, WellKnownExpressions.Decrement)]
    [InlineData("$increment(count)", WellKnownExpressions.Increment)]
    [InlineData(" $count", WellKnownExpressions.Count)]
    [InlineData(" \t$increment", WellKnownExpressions.Increment)]
    [InlineData(" $decrement", WellKnownExpressions.Decrement)]
    void should_recognize_the_existing_counter_forms(string expression, string operation)
    {
        var typeFormats = new TypeFormats();
        IReadModelPropertyExpressionResolver resolver = operation switch
        {
            WellKnownExpressions.Count => new CountExpressionResolver(typeFormats),
            WellKnownExpressions.Increment => new IncrementExpressionResolver(typeFormats),
            _ => new DecrementExpressionResolver(typeFormats)
        };

        resolver.CanResolve("total", expression).ShouldBeTrue();
        resolver.CanResolve("total", $"`literal {expression}`").ShouldBeFalse();
    }
}
