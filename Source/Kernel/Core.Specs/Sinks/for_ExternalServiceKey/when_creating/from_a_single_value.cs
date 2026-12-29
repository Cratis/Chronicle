// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceKey.when_creating;

public class from_a_single_value : Specification
{
    ExternalServiceKey _key;

    void Because() => _key = ExternalServiceKey.From("customer-1");

    [Fact] void should_not_be_composite() => _key.IsComposite.ShouldBeFalse();
    [Fact] void should_be_the_value() => _key.Text.ShouldEqual("customer-1");
}
