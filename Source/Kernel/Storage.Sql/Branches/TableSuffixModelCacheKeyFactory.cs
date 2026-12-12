// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Cratis.Chronicle.Storage.Sql.Branches;

/// <summary>
/// Represents a model cache key factory that keeps one model per rehearsal or branch, since each names its tables differently.
/// </summary>
public class TableSuffixModelCacheKeyFactory : IModelCacheKeyFactory
{
    /// <inheritdoc/>
    public object Create(DbContext context, bool designTime) =>
        (context.GetType(), (context as ITableDbContext)?.TableName, TableSuffixes.Of(context).Value, designTime);
}
