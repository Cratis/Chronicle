// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace Cratis.Chronicle.Configuration.for_CrashDumps;

public class when_validating_a_negative_count : Specification
{
    ChronicleOptions _options;
    IEnumerable<ValidationResult> _errors;

    void Establish() => _options = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        [$"{ChronicleOptions.SectionPath}:CrashDumps:Retain"] = "-1"
    }).Build().GetSection(ChronicleOptions.SectionPath).Get<ChronicleOptions>()!;

    void Because() => _errors = _options.Validate(new ValidationContext(_options)).ToArray();

    [Fact] void should_reject_the_configuration() => _errors.ShouldContain(error => error.MemberNames.Contains("CrashDumps.Retain"));
}
