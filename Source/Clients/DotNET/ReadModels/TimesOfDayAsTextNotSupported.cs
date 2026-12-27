// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// The exception that is thrown when read models ask for times of day as text and the connected kernel does not know that choice.
/// </summary>
/// <param name="readModels">The identifiers of the read models.</param>
public class TimesOfDayAsTextNotSupported(IEnumerable<string> readModels)
    : Exception($"The connected kernel does not support times of day as text, which these read models ask for with [TimesOfDayAsText]: {string.Join(", ", readModels.Select(_ => $"'{_}'"))}. Upgrade the kernel before registering them, and then start the application again.");
