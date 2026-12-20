// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events;

/// <summary>
/// Attribute to adorn types for providing metadata that tells that the event is a tombstone event type.
/// </summary>
/// <remarks>
/// The attribute has no effect: it does not close an event source or stream, reject later appends or change the event type identity.
/// Use <see cref="Constraints.ClosesStreamAttribute"/> on a closing event type instead.
/// </remarks>
[Obsolete("The attribute has no effect. Use [ClosesStream] on a closing event type instead.")]
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class TombstoneAttribute : Attribute;
