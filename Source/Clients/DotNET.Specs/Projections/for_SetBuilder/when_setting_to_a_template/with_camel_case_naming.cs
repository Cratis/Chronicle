// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;

namespace Cratis.Chronicle.Projections.for_SetBuilder.when_setting_to_a_template;

public class with_camel_case_naming : Specification
{
    [Theory]
    [InlineData("${FirstName} ${LastName}", "`${firstName} ${lastName}`")]
    [InlineData("${$eventSourceId}#${$eventContext(SequenceNumber)}", "`${$eventSourceId}#${$eventContext(sequenceNumber)}`")]
    void should_apply_the_policy_to_paths_but_not_the_template_text(string template, string expected)
    {
        var builder = new SetBuilder<object, object, string, object>(new object(), "fullName", new CamelCaseNamingPolicy());
        builder.ToTemplate(template);
        builder.Build().ShouldEqual(expected);
    }
}
