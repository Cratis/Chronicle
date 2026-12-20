<!-- cratis-ai-managed: skills/cratis-performance-review/references/elixir.md -->
# Elixir performance checks

## Finite reads

- Use `Cratis.Arc.MongoDB.page` with the `{ctx, document_module}` scope so it
  reads `ctx.query`. It counts the filter, then sorts and windows the result in
  MongoDB. `:sort` supplies a fallback; `:page` and `:page_size` override the
  requested window. Validate the window and order stably. Without a positive
  page size this helper returns all matches; enforce a cap in the application.
- Not supported in this SDK: returning a provider-backed queryable for Arc to
  translate — query the provider directly and return `Cratis.Arc.Page` with
  `items`, `total`, `page` and `size`. Arc does not slice it again. Plain lists
  from a many-result query are sorted and paged in memory; bound those inputs.

## Live queries

`Cratis.Arc.MongoDB.watch` on the observable query re-runs it on collection
changes using the subscription's tenant. The change stream is shared per
resolved database; that does not share the cost of the queries themselves.
If the query calls `page`, budget both its filtered count and its page read.

## Observer delivery

Declare `:batch_size` on the Chronicle reactor or reducer for `:max_events`,
`:max_bytes`, `:max_delay_milliseconds` (not applied by the kernel) and reducer
`:max_concurrency`. Account for reducer state and wire overhead in the delivery
limit; choose concurrency one only when independent folds cannot overlap.

## Projection variants

Use `variant_of` with an identity module and `:key`, plus `enters_on` to mark
what may create the variant. Review that non-entry handlers only update existing
instances. Use `no_auto_map` on a read model to opt out of conventional copies
for the entire model or the named fields.
