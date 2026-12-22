// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.ProtectedValues;

namespace Cratis.Chronicle.Events.for_EventTypes.given;

public static class protected_event_types
{
    [PII]
    public record Email(string Value) : ConceptAs<string>(Value);

    public record Age(int Value) : ConceptAs<int>(Value);

    [Encrypted]
    public record ApiKey(string Value) : ConceptAs<string>(Value);

    public record Nickname(string Value) : ConceptAs<string>(Value);

    [EventType]
    public record WithProtectedConcept(Email? Value = null, Nickname? Other = null);

    [EventType]
    public record WithProtectedProperty([property: PII] Age? Value = null, Nickname? Other = null);

    [EventType]
    public record WithProtectedItems(IReadOnlyList<Email>? Value = null, Nickname? Other = null);

    [EventType]
    public record WithEncryptedConcept(ApiKey? Value = null, Nickname? Other = null);
}
