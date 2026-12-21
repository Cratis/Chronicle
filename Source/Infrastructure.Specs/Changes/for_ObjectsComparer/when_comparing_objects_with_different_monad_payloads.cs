// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;

namespace Cratis.Chronicle.Changes.for_ObjectComparer;

public class when_comparing_objects_with_different_monad_payloads : given.an_object_comparer
{
    record Container(Option<Payload> Value);
    record Payload(string Name);

    IEnumerable<PropertyDifference> _differences;

    void Because() => comparer.Compare(new Container(new Payload("left")), new Container(new Payload("right")), out _differences);

    [Fact] void should_report_the_changed_payload_property() =>
        _differences.Single().PropertyPath.Path.ShouldEqual($"{nameof(Container.Value)}.{nameof(Payload.Name)}");
}
