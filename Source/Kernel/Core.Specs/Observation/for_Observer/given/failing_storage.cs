// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// Storage whose writes can be made to fail.
/// </summary>
/// <typeparam name="T">The type of state.</typeparam>
public class failing_storage<T> : IStorage<T>, IStorageStats
    where T : new()
{
    public bool FailWrites { get; set; }
    public Exception Error { get; set; } = new IOException("The write failed");
    public int Writes { get; private set; }
    public T State { get; set; } = new();
    public TestStorageStats Stats { get; } = new();
    public string Etag => string.Empty;
    public bool RecordExists => true;

    public Task ReadStateAsync() => Task.CompletedTask;

    public Task WriteStateAsync()
    {
        if (FailWrites) throw Error;
        Writes++;
        return Task.CompletedTask;
    }

    public Task ClearStateAsync() => Task.CompletedTask;
}
