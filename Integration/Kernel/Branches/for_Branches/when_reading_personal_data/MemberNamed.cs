// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_personal_data;

/// <summary>
/// A member was given a name.
/// </summary>
/// <param name="Name">The member's personal name.</param>
[EventType]
public record MemberNamed([property: PII] string Name);
