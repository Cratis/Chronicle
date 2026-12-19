---
name: cratis-arc-page-query
description: Use when an existing Arc collection query needs server-side paging, sorting and a filtered total, including a live page. Not for declaring the query itself (use cratis-arc-expose-query).
compatibility: Requires an Arc backend with the read model and its storage already connected.
---
<!-- cratis-ai-managed: skills/cratis-arc-page-query/SKILL.md -->

# Return one page of a query

A page answers two questions: **which rows belong in this window, and how many rows match before the window?** Paging and sorting are query controls, not business arguments. A page request alone does not make every return type pageable. For a single record, use a single-result query. For a window of stored Chronicle instances without an Arc query contract, consider Chronicle materialized reads instead; a window alone does not establish a total.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path: let storage own the page

1. Start from the same tenant-scoped, authorized selection for both reads. Apply business filters **before** counting or paging; even a count of hidden rows leaks information.
2. Use the SDK's database-backed page mechanism. Leave the source unexecuted for a provider renderer, or pass the request controls to the store's page operation. Count the selection before limiting it. Order it before skipping `page × pageSize` rows and taking at most `pageSize`. Do not window the result again.
3. Choose a stable default order ending in a unique key. A requested sort may replace that order: preserve a unique tie-breaker in the provider or offer only unique sort keys. A tie-breaker stabilizes unchanged data; separate reads are not a snapshot across writes.
4. Request pages from the backend rather than slicing in the frontend. Check the returned identities **and** total as described below.

## Capability catalog

| Operation or option | What it does and when to use it |
| --- | --- |
| `page` | Select the zero-based window; send `0` for the first. |
| `pageSize` | Request a positive row limit; sending it is what turns paging on. Without it, do not assume a server-side cap. |
| `sortBy` | Select one public field for a caller-chosen order; map it to a known model field rather than passing raw input to storage. |
| `sortDirection` | Send `asc` or `desc` with the field to specify the direction without relying on parser defaults. |
| Structured query | On QUERY endpoints send `paging: { page, pageSize }` and `sorting: { field, direction }` alongside `arguments`, not inside them. Reserve the four GET control names as well. |
| Request context | Read the bound controls when forwarding the request to a repository or writing a renderer. |
| Database page adapter | Use the store integration to count, order and window the filtered selection without loading every match. |
| Provider-cut page | If the repository owns those operations, return a recognized page containing its window and full total, not just the items. Confirm the applied sort where required. |
| In-memory rendering | For bounded data only, use a supported collection shape or opt into a slice renderer. A plain list is not universally sorted, counted or sliced. |
| Custom renderer | When a provider exposes a new source type, register its renderer to return windowed data and authoritative metadata. |
| Sort policy | Allow only fields the caller may rank by; unknown-field handling varies, so enforce the policy before rendering rather than relying on a database error. |
| Paging policy | Where reads must be bounded, reject oversized requests and unpaged reads that cannot be served in full. Never truncate silently. |
| `paging.page` | Read the zero-based index of the delivered page. |
| `paging.size` | Read the response page size (not the number of rows actually delivered). |
| `paging.totalItems` | Display the count of authorized matches, including those outside this window. |
| `paging.totalPages` | Use the page count for navigation; for active paging this is the total divided by size, rounded up. |
| Live page | When the list must reflect changes, use an observable collection source that reapplies the window and updates its count. Select a subscription with matching page, size and sort when navigating. Do not page single-result observations. Some SDKs window each bounded snapshot in memory instead of in storage; your language reference states which and the bound. |
| Generated client controls | For a collection proxy use its paging helper to change page, size and sort; use its Suspense variant in a Suspense view. See `cratis-arc-generate-proxies` for the client side. |

## Verify the boundary

Names here are illustrative. With three matching tickets and one excluded ticket, keep the caller, tenant, filters and data fixed. Request `?page=0&pageSize=2&sortBy=id&sortDirection=asc`, then change only `page` to `1`. Expect two IDs, then the remaining ID; both totals must be three, both page counts two. If the second page is empty, check for double windowing; if the total drops to one, check whether the provider counted the window instead of the selection.

Save the responses and run `node scripts/check-pages.mjs first.json second.json id` from the skill directory. Expect `Distinct rows per page: 2 1`; inspect the metadata separately. For a live page, change a matching row so it crosses the page boundary and verify that the delivered collection reflects the new order.
