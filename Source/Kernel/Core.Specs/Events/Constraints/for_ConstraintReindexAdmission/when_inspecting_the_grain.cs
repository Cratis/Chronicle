// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Orleans.Concurrency;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmission;

/// <summary>
/// Admission only holds while one activation per key handles one call at a time.
/// </summary>
public class when_inspecting_the_grain : Specification
{
    Type[] _types;

    void Because() => _types = [typeof(ConstraintReindexAdmission), typeof(IConstraintReindexAdmission)];

    [Fact] void should_not_be_reentrant() =>
        _types.Any(type => type.IsDefined(typeof(ReentrantAttribute), true) || type.IsDefined(typeof(MayInterleaveAttribute), true)).ShouldBeFalse();

    [Fact] void should_not_be_a_stateless_worker() =>
        _types.Any(type => type.IsDefined(typeof(StatelessWorkerAttribute), true)).ShouldBeFalse();

    [Fact] void should_not_interleave_any_method() =>
        _types.SelectMany(type => type.GetMethods())
            .Any(method => method.IsDefined(typeof(AlwaysInterleaveAttribute), true) || method.IsDefined(typeof(ReadOnlyAttribute), true))
            .ShouldBeFalse();
}
