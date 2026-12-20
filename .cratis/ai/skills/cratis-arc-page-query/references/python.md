<!-- cratis-ai-managed: skills/cratis-arc-page-query/references/python.md -->
# Python: page and sort a query

The client sends `page` (zero-based), `pageSize`, `sortBy` (a wire field name) and `sortDirection` (`asc`, `ascending`, `desc`, `descending`; anything else answers `400`) in the query string, or as `paging` and `sorting` in the JSON body of the `QUERY` method. The result's `paging` reports `page`, `size`, `totalItems` and `totalPages`.

- A query returning a list is sorted and paged in memory by Arc, which is only right for small sets.
- To page in the store, return an object with an async `page(context)` method returning `(items, total)`, and keep the return annotation `list[Model]` so the proxy stays an enumerable query:

```python
from cratis_arc import QueryContext

class BookPage:
    async def page(self, context: QueryContext) -> tuple[list[Book], int]:
        start = context.paging.skip
        size = context.paging.page_size or len(BOOKS)
        return BOOKS[start : start + size], len(BOOKS)
```

- MongoDB's `Collection.query(filter, sort=)` is such an object (`cratis-arc-connect-storage`). A query can also take `QueryContext` for `paging`, `sorting` and the raw `arguments`.
- Done when a request for `page=1&pageSize=2` returns the second page and a `paging.totalItems` that counts every item.
