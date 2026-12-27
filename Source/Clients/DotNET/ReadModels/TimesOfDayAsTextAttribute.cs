// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Stores the times of day of a read model as text, which keeps every decimal of a second.
/// </summary>
/// <remarks>
/// <para>
/// Put it on a read model type - model-bound, filled by a projection or by a reducer. Without it MongoDB stores a
/// <see cref="TimeOnly"/> as a date, which keeps whole milliseconds only.
/// </para>
/// <para>
/// Adding or removing it replays the read model, because the stored documents change format. The kernel refuses it for a sink that
/// cannot store times of day as text. It has no effect on a passive read model, which stores nothing.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false)]
public sealed class TimesOfDayAsTextAttribute : Attribute;
