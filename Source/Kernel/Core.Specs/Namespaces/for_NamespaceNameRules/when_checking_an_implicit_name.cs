// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceNameRules;

public class when_checking_an_implicit_name : Specification
{
    [Theory]
    [InlineData("orders", true)]
    [InlineData("orders~staging", true)]
    [InlineData("orders~main~abcdefghij", true)]
    [InlineData("orders~#1", false)]
    [InlineData("orders~", false)]
    public void should_admit_only_plain_or_scoped_names(string name, bool admitted) =>
        NamespaceNameRules.IsAdmissibleImplicitName(name).ShouldEqual(admitted);
}
