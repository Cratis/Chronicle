// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Services.for_RefusalFingerprint;

public class when_fingerprinting_a_value : Specification
{
    const string Value = "the-connection";
    string _unkeyed;
    string _first;
    string _second;
    string _empty;

    void Establish() => _unkeyed = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Value)).AsSpan(0, 4));

    void Because()
    {
        _first = RefusalFingerprint.Of(Value);
        _second = RefusalFingerprint.Of(Value);
        _empty = RefusalFingerprint.Of(string.Empty);
    }

    [Fact] void should_correlate_the_same_value_within_the_process() => _first.ShouldEqual(_second);
    [Fact] void should_not_match_the_unkeyed_sha256_prefix() => _first.ShouldNotEqual(_unkeyed);
    [Fact] void should_report_none_for_an_empty_value() => _empty.ShouldEqual("none");
}
