<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/go.md -->
# Enroll a Go decision before the owner commits

The released Go client does not enroll decision reads against the current kernel: its capability check requires the exact server and protocol it was characterized against. Delegate the entire decision and append to a supported writer. Do not bypass compatibility checking.

If an existing deployment already admits Go decision reads, use the following same-owner pattern; it is not an upgrade or installation recipe.

Register a supported event-source-keyed projection, begin a transaction against the same store's event log and retain its owner. Import the decision and transaction packages:

```go
import (
	"github.com/cratis/chronicle.go/readmodels"
	"github.com/cratis/chronicle.go/transactions"
)
```

Inside the decision function, read with the transaction's participant `unit`:

```go
reader := readmodels.DecisionsFor(store.ReadModels(), model)
read, err := reader.Get(transactions.WithUnitOfWork(ctx, unit), key)
```

Handle errors first, then check `read.Instance.Exists` before using its value. Stage only the resulting events and let the owner commit once. Inspect both the operation error and the returned disposition and result error. Do not retry an ambiguous write. To prove the guard, let another writer change the same admitted history between `Get` and commit; expect the whole stale batch to be refused.
