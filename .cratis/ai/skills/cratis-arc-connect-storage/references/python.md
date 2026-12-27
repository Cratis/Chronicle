<!-- cratis-ai-managed: skills/cratis-arc-connect-storage/references/python.md -->
# Python: connect storage

`cratis-arc-mongodb` provides tenant-aware MongoDB collections with paging and sorting in the database and change-stream observable queries (PyMongo's async API). There is no relational or ORM integration: for another store, register your own service (`arc.services.add_scoped`) and use the `page(context)` hook for paged queries. Chronicle read models are read through `cratis-arc-chronicle` (`cratis-arc-declare-command`).

```python
from cratis_arc_mongodb import Collection, MongoDB

arc.use(MongoDB(url="mongodb://localhost:27017/?replicaSet=rs0", database="library"))

@read_model
class Author(BaseModel):
    id: AuthorId
    first_name: str

    @query
    async def all_authors(authors: Collection[Author]) -> list[Author]:
        return authors.query(sort="first_name")   # paged and sorted in MongoDB

@command
class RegisterAuthor(BaseModel):
    first_name: str

    async def handle(self, authors: Collection[Author]) -> AuthorId:
        author_id = AuthorId(uuid4())
        await authors.insert(Author(id=author_id, first_name=self.first_name))
        return author_id
```

- Options: `url` (default `MONGODB_URL`; keep credentials out of source), `database` (required, the default tenant's), `naming_policy` (`"camel_case"` default), `database_resolver`, `server_resolver`, `connection_resolution`, `max_pool_size`, `poll_interval`, `client_options`. Clients close on shutdown.
- Declare `Collection[T]` as a parameter of a query, handler, `provide` or validator; the operation's tenant picks the database. Use `mongodb.collection(Author, tenant="acme")` in jobs and startup code.
- Methods: `find`, `find_one`, `find_by_id`, `count`, `insert` (`DuplicateKeyError` on a taken id or unique index), `insert_many` (`BulkWriteError`), `upsert`, `replace`, `update(id, {"$set": ...})`, `delete`, `delete_many`, `query`, `observe`, `observe_one`, `observe_by_id`, `create_index(..., unique=True)`. Filters use Python field names and values (`id` becomes `_id`); other `$` keys pass through as raw MongoDB, so never build a filter from unvalidated request input.
- Stored shapes match Arc on .NET (UUID as binary subtype 4, `Decimal` as `Decimal128`, enums by value), so a database can be shared with Chronicle's projected read models.
- Observable queries need a replica set (a one-node `--replSet` is enough); without change streams set `poll_interval`.
- Done when a command inserts into the tenant's database and the query returns the document, with a second tenant seeing none.
