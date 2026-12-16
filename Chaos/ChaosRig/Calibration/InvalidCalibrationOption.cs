// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// The exception that is thrown when a calibration option is missing, repeated, unknown or invalid.
/// </summary>
/// <param name="option">The option name.</param>
internal sealed class InvalidCalibrationOption(string option) : ArgumentException($"Invalid calibration option: {option}");
