// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.ScheduledAppends;

/// <summary>
/// The exception thrown when a custom provider does not support scheduled append storage.
/// </summary>
public class ScheduledAppendsStorageNotSupported() : Exception("The storage provider does not support scheduled appends.");
