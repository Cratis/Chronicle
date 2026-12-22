// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Observation.for_ExceptionFailureKindExtensions;

public class when_classifying_an_unreachable_key_store : Specification
{
    [Fact] void should_classify_held_content_as_unavailable() => new ProtectedContentUnavailable("my-event", 42UL).ToFailureKind().ShouldEqual(FailureKind.ProtectedContentUnavailable);
}
