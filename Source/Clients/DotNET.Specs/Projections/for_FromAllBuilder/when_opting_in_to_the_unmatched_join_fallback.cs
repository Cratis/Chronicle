// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections.ModelBound.for_ModelBoundProjectionBuilder.given;

namespace Cratis.Chronicle.Projections.for_FromAllBuilder;

public class when_opting_in_to_the_unmatched_join_fallback : Specification
{
    record ReadModel(Guid Id, int Count);

    FromAllBuilder<ReadModel> _builder;
    Contracts.Projections.FromEveryDefinition _result;
    Contracts.Projections.FromEveryDefinition _default;

    void Establish() => _builder = new(new TestNamingPolicy());

    void Because()
    {
        _default = new FromAllBuilder<ReadModel>(new TestNamingPolicy()).Build();
        _builder.WithUnmatchedJoinFallback();
        _result = _builder.Build();
    }

    [Fact] void should_set_the_fallback() => _result.UnmatchedJoinFallback.ShouldBeTrue();
    [Fact] void should_leave_the_fallback_off_by_default() => _default.UnmatchedJoinFallback.ShouldBeFalse();
}
