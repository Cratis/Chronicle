// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints.V2.for_V2DbContext;

public class when_tracking_identifiers_that_differ_only_in_case_on_sql_server : Specification
{
    V2DbContext _context;
    int _authorities;
    int _bindings;
    int _perValueClaims;
    int _perEventSourceClaims;

    void Establish() => _context = Create("Claims");

    void Because()
    {
        foreach (var identifier in new[] { "abc", "ABC" })
        {
            _context.Attach(new V2Authority(identifier, "sequence", "constraint", Guid.Empty, true, null, 0));
            _context.Attach(new V2Binding(identifier, "sequence", "constraint", UniqueConstraintMode.PerEventSource, $"table-{identifier}"));
            _context.Attach(new V2Claim("scope", identifier, $"value-{identifier}", 0, null));
            _context.Attach(new V2Claim(identifier, "owner", $"scoped-{identifier}", 0, null));
        }

        _authorities = _context.ChangeTracker.Entries<V2Authority>().Count();
        _bindings = _context.ChangeTracker.Entries<V2Binding>().Count();
        _perEventSourceClaims = _context.ChangeTracker.Entries<V2Claim>().Count();

        using var perValue = Create("Claims", UniqueConstraintMode.PerValue);
        foreach (var identifier in new[] { "abc", "ABC" })
        {
            perValue.Attach(new V2Claim("scope", "owner", identifier, 0, null));
        }
        _perValueClaims = perValue.ChangeTracker.Entries<V2Claim>().Count();
    }

    void Destroy() => _context.Dispose();

    [Fact] void should_track_both_authorities() => _authorities.ShouldEqual(2);
    [Fact] void should_track_both_bindings() => _bindings.ShouldEqual(2);
    [Fact] void should_track_claims_whose_event_source_or_scope_differ_only_in_case() => _perEventSourceClaims.ShouldEqual(4);
    [Fact] void should_track_both_claims_keyed_by_value() => _perValueClaims.ShouldEqual(2);

    static V2DbContext Create(string table, UniqueConstraintMode mode = UniqueConstraintMode.PerEventSource) =>
        new(
            new DbContextOptionsBuilder<V2DbContext>()
                .UseSqlServer("Server=localhost;Database=model-only;TrustServerCertificate=true")
                .WithoutServiceProviderCaching()
                .Options,
            table,
            mode);
}
