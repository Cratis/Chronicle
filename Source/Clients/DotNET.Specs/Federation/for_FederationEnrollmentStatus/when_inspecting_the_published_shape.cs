// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationEnrollmentStatus;

/// <summary>
/// Assemblies compiled against an earlier client bind to the constructor and Deconstruct by their exact signatures,
/// so every shape a released client shipped must keep existing, or those assemblies fail with a MissingMethodException.
/// </summary>
public class when_inspecting_the_published_shape : Specification
{
    static readonly Type[] _enrollment =
    [
        typeof(bool),
        typeof(string),
        typeof(string),
        typeof(DateTimeOffset?),
        typeof(DateTimeOffset?),
        typeof(string),
        typeof(string),
        typeof(bool)
    ];

    static readonly Type[] _session = [.. _enrollment, typeof(bool), typeof(DateTimeOffset?), typeof(string)];
    static readonly Type[] _denial = [.. _session, typeof(bool)];

    Type[][] _constructors;
    Type[][] _deconstructs;

    void Because()
    {
        var type = typeof(FederationEnrollmentStatus);
        _constructors = [.. type.GetConstructors().Select(_ => _.GetParameters().Select(p => p.ParameterType).ToArray())];
        _deconstructs = [.. type.GetMethods()
            .Where(_ => _.Name == nameof(FederationEnrollmentStatus.Deconstruct))
            .Select(_ => _.GetParameters().Select(p => p.ParameterType.GetElementType()!).ToArray())];
    }

    [Fact] void should_keep_the_constructor_published_with_the_enrollment() => _constructors.Any(_ => _.SequenceEqual(_enrollment)).ShouldBeTrue();
    [Fact] void should_keep_the_constructor_published_with_the_session_state() => _constructors.Any(_ => _.SequenceEqual(_session)).ShouldBeTrue();
    [Fact] void should_keep_the_constructor_published_with_the_denial() => _constructors.Any(_ => _.SequenceEqual(_denial)).ShouldBeTrue();
    [Fact] void should_keep_the_deconstruct_published_with_the_enrollment() => _deconstructs.Any(_ => _.SequenceEqual(_enrollment)).ShouldBeTrue();
    [Fact] void should_keep_the_deconstruct_published_with_the_session_state() => _deconstructs.Any(_ => _.SequenceEqual(_session)).ShouldBeTrue();
    [Fact] void should_keep_the_deconstruct_published_with_the_denial() => _deconstructs.Any(_ => _.SequenceEqual(_denial)).ShouldBeTrue();
}
