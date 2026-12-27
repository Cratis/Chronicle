// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// The exception that is thrown when read models ask for times of day as text and the connected kernel does not know that choice, or was not asked because the compatibility check is skipped.
/// </summary>
/// <param name="readModels">The identifiers of the read models.</param>
public class TimesOfDayAsTextNotSupported(IEnumerable<string> readModels)
    : Exception($"The connected kernel has not said that it supports times of day as text, which these read models ask for with [TimesOfDayAsText]: {string.Join(", ", readModels.Select(_ => $"'{_}'"))}. Upgrade the kernel, do not skip the compatibility check, and then start the application again.");
