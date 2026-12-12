// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Storage.Sql.Branches;

/// <summary>
/// Represents the options extension that says which rehearsal or branch a database context works for.
/// </summary>
/// <param name="suffix">The <see cref="BranchSuffix"/> every table of the context is named with.</param>
/// <remarks>
/// A rehearsal or branch keeps its tables in the database of the namespace it belongs to, named with its suffix. The
/// services <see cref="TableSuffixes.Configure{TDbContext}"/> replaces read the suffix from here, so contexts of every
/// rehearsal and branch share one internal service provider.
/// </remarks>
public sealed class TableSuffixOptionsExtension(BranchSuffix suffix) : IDbContextOptionsExtension
{
    ExtensionInfo? _info;

    /// <summary>
    /// Gets the <see cref="BranchSuffix"/> of the rehearsal or branch.
    /// </summary>
    public BranchSuffix Suffix { get; } = suffix;

    /// <inheritdoc/>
    public DbContextOptionsExtensionInfo Info => _info ??= new ExtensionInfo(this);

    /// <inheritdoc/>
    public void ApplyServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public void Validate(IDbContextOptions options)
    {
    }

    sealed class ExtensionInfo(TableSuffixOptionsExtension extension) : DbContextOptionsExtensionInfo(extension)
    {
        public override bool IsDatabaseProvider => false;

        public override string LogFragment => $"TableSuffix={((TableSuffixOptionsExtension)Extension).Suffix.Value} ";

        /// <summary>The suffix is read per context, so it never needs a service provider of its own.</summary>
        /// <returns>The same hash for every suffix.</returns>
        public override int GetServiceProviderHashCode() => 0;

        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) => other is ExtensionInfo;

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo) =>
            debugInfo["Cratis:TableSuffix"] = ((TableSuffixOptionsExtension)Extension).Suffix.Value;
    }
}
