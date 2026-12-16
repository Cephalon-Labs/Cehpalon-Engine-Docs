# 15 December 2026 · Live worker sessions and Qdrant isolation

The [integration plan](../planning/2026-12-15-engine-development-plan.md#4-combine-the-independently-verified-boundaries) called for a common Engine revision and a controlled revocation between the pending order read and the reservation. Both consumer proofs use [Engine `c71e2500e8db0d11076798affc4a0739741986ac`](https://github.com/Cephalon-Labs/Cehpalon-Engine/tree/c71e2500e8db0d11076798affc4a0739741986ac) and SDK 11.0.100. No Engine code changed. All four tracked items remain M0.

## Worker authentication and recovery

[Samples #13](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/13) merged at `8ab1ec4cea4ade81f52c717d8531683d49bad20d`. Use the [live worker instructions](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/8ab1ec4cea4ade81f52c717d8531683d49bad20d/multitenant-business/order-replay-proof#live-worker-scenario) with a new output directory for each attempt. The fixture runs Keycloak 26.8.1 over loopback HTTPS, PostgreSQL 18.6 under a restricted runtime role with forced row security, and RabbitMQ 4.4.0 with one quorum queue.

The two legacy controls used different Engine pins. Before the joined run, the local Linux harness loaded both original runners at Samples `f6b030be73846f19f28518336479593a77eeac1a` and overrode only the in-memory Engine pin. All 13 issuer cases and 11 synthetic worker checkpoints passed. The final workflows run the updated source directly, including the common pin.

The [first attempt](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49537409603) failed in the live case. The local run stopped after four checkpoints. A diagnostic run isolated the token profile check. The second user was created through the admin API and received both the API and account audiences. The imported user had just the API audience. The correction imports both users together with separate credentials and subjects. The exact API audience check and required signed validity window remain intact.

The controller supplies each worker with a separate login. It owns the admin credential and sends the access token through stdin. The worker authenticates in a fresh ASP.NET Core scope and calls introspection once per dispatch. A checked tenant membership remains fixture-provisioned. The order message supplies no login or authorization.

| Worker phase | Introspection in dispatch order | Observed result |
| --- | --- | --- |
| B inspects B and receives A's delivery | Active, active | Cross-tenant reserve denied. One delivery requeued. |
| A reads its pending order and pauses for session deletion | Active, inactive | Same unexpired token authenticated. No membership lookup after revocation. One delivery requeued. |
| Fresh A login receives the original delivery | Active, active | Reserve committed and ledger inspected. Process exited with code 77 before acknowledging. |
| A receives two duplicates after restart | Active, active | One redelivery and one new copy acknowledged. No second mutation. |

Both denials left the reserve handler count at zero and opened no additional store transaction. The independent SQL and broker snapshots after each denial equal the snapshot after the first restart. Both orders remained pending, with stock 10 and 20. The authorized commit changed only A to revision 1 and stock 8. After the publisher retry, duplicate acknowledgements and final restart, A had one inbox row and B retained stock 20 at revision 0. Both queue counters were zero.

The [worker report](../evidence/live-worker-1215/worker.json) retains the eight phases, eleven checkpoints, three graceful broker restarts, four session sequences and cleanup receipts from [main](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49538649300). Host details and binary hashes are omitted. Phase results, ledger and queue observations, source hashes, session checks and cleanup matched the [PR run](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49538168416) and the clean Linux run. The six offline pipe checks cover incomplete messages, ordering, timeout, admin failure and unexpected diagnostics. The [standalone Keycloak and retrieval checks](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49538649213) also passed.

### Reading the worker report after 16 December

The retained report now uses the same `source_files` array as the [live API report](2026-12-16-orders-and-embeddings.md#reading-the-retained-evidence). Each record separates a source path from its SHA-256 checksum. All 23 digests matched the Git blobs at the Samples revision above. No worker observations changed.

To reproduce the [original retained JSON](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/7db5ed3473fb853bd35272a5d5da561e93956413/internal/evidence/live-worker-1215/worker.json), replace the array in place with the ordered `source` map. This check runs from the Docs root.

```python
import hashlib
import json
from pathlib import Path

report = json.loads(Path("internal/evidence/live-worker-1215/worker.json").read_bytes())
original = {}
for key, value in report.items():
    if key == "source_files":
        original["source"] = {item["path"]: item["sha256"] for item in value}
    else:
        original[key] = value
data = (json.dumps(original, indent=2) + "\n").encode("utf-8")
assert hashlib.sha256(data).hexdigest() == "522d8f24567a24b208a237be4eeda28545454df9662a155bcd6239f546a4916d"
```

## Tenant-scoped vector search

[Samples #14](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/14) merged at `399988494ea437a565ea3b4ec1d404a5dd07d66d`. Follow the [Qdrant reproduction guide](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/399988494ea437a565ea3b4ec1d404a5dd07d66d/ai-retrieval). The controller seeded a single shard in Qdrant 1.20.0 with a tenant keyword index and twelve fixed 1,024-dimensional cosine vectors. The two tenants share local IDs 1 through 6. The controller verified that unfiltered search placed B in all five leading positions. It also checked that unauthenticated collection access and writes using the reader credential failed.

The application derived the filter from the checked tenant before submitting the query. Only the two authorized searches called Qdrant. The resulting local IDs were 5, 6, 4, 3, 2 for A and 1, 2, 3, 4, 5 for B. The handler checked the full batch for distinct IDs, expected text and scoped citations. No result was returned for missing or mismatched filters, revoked membership or unauthorized routes. The reader key restricts writes. Tenant separation still depends on the application filter and payload checks.

The [Qdrant report](../evidence/live-worker-1215/qdrant.json) matched the local Linux run. Both the [PR](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49538787683) and [main](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49539049859) passed 11 Qdrant controls, the 13 scripted Tier F controls and 13 standalone Keycloak cases.

### Additional local payload checks

A separate disposable Qdrant run on Linux reused the same Release assembly and twelve points from Samples #14. The unmodified corpus passed first. For each row below, start from the original A point 5, change only the named payload field, upsert with `wait=true` and run the read-only consumer with a fresh output path.

| Changed field | Value | Process exit | Report written |
| --- | --- | ---: | --- |
| `citation` | `B/5` | 1 | No |
| `text` | `policy-B-5` | 1 | No |
| `chunk_id` | 4 | 1 | No |

Restoring the original point returned exit zero and a complete report. The fixture verified cleanup. These three local checks are outside the eleven hosted controls. They establish rejection of these specific inconsistencies against the fixture's known payloads. Arbitrary content still requires trustworthy labels and provenance.

## Coverage and next steps

- [#7](../../tasks/7.md) and [#8](../../tasks/8.md) cover denial at the next protected worker dispatch. Work already admitted, cluster propagation and externally managed membership still need separate tests.
- [#15](../../tasks/15.md) moved to In Progress. Creation, publishing and final independent verification retain synthetic authority. The API path, multi-node behavior, throughput, backlog and latency gates remain open.
- [#17](../../tasks/17.md) uses a real vector store and fixed vectors. The [Tier R workload](../validation/ai-retrieval-workload.md) requires real embeddings and a frozen bilingual evaluation set. No model was downloaded or invoked.
- The Small API build checks verify compatibility only. They provide no reference timing. Actual person-hours remain unknown.
