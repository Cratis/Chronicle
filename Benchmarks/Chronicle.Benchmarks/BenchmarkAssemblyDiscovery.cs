// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Types;

namespace Cratis.Chronicle.Benchmarks;

/// <summary>
/// Represents an <see cref="ICanProvideAssembliesForDiscovery"/> that always includes the benchmark and client assemblies.
/// </summary>
/// <remarks>
/// The default discovery reads the project references of the entry assembly. BenchmarkDotNet runs most benchmarks from a
/// generated program that also references these assemblies by file path, so its dependency file does not list them as
/// projects and the default discovery skips them.
/// </remarks>
/// <param name="discovered">The discovery to extend.</param>
public class BenchmarkAssemblyDiscovery(ICanProvideAssembliesForDiscovery discovered) : ICanProvideAssembliesForDiscovery
{
    static readonly Assembly[] _required = [typeof(BenchmarkAssemblyDiscovery).Assembly, typeof(ChronicleClient).Assembly];

    /// <inheritdoc/>
    public IEnumerable<Assembly> Assemblies => [.. discovered.Assemblies, .. Missing];

    /// <inheritdoc/>
    public IEnumerable<Type> DefinedTypes => [.. discovered.DefinedTypes, .. Missing.SelectMany(assembly => assembly.DefinedTypes)];

    IEnumerable<Assembly> Missing => _required.Except(discovered.Assemblies);

    /// <inheritdoc/>
    public void Initialize() => discovered.Initialize();
}
