// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_ShapeEventMapping;

public class when_mapping_without_subject : given.a_shape_event
{
    EventToAppendToStorage _mapped = default!;

    void Because() => _mapped = ShapeEventMapping.ToAppend(Event with { Subject = null }, Schema, Converter);

    [Fact] void should_leave_the_subject_absent() => _mapped.Subject.ShouldBeNull();
}
