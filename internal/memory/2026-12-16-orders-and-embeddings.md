# 16 December 2026 · Live order admission and bilingual retrieval preparation

The [integration plan](../planning/2026-12-15-engine-development-plan.md#5-integration-checks) called for a protected order endpoint and a reproducible dataset with a separate embedding adapter. The only runtime code changes were in Samples. The order replay and tenant isolation controls pin [Engine c71e2500e8db0d11076798affc4a0739741986ac](https://github.com/Cephalon-Labs/Cehpalon-Engine/tree/c71e2500e8db0d11076798affc4a0739741986ac) with SDK 11.0.100. The offline dataset generator and local llama.cpp adapter use Python directly. All five issues remain M0.

## Order admission, #7, #8 and #15

[Samples #15](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/15) merged at `d73b546c118b668542ed98a9f85741d45addd973`. Reproduce with the [live API instructions](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/d73b546c118b668542ed98a9f85741d45addd973/multitenant-business/order-replay-proof#live-order-api-and-worker) from a clean Linux checkout and a new output directory. The controller owns Keycloak 26.8.1, PostgreSQL 18.6 and RabbitMQ 4.4.0. The loopback Kestrel endpoint accepts one fixed command. The controller supplies the trusted A subject. The route selects a target. The API and worker each have four distinct sessions.

| HTTPS request | Status | Observation |
| --- | ---: | --- |
| Anonymous, malformed or signed for another audience | 401 | Bearer challenge, no introspection |
| Body or query override | 400 | Rejected before dispatch |
| B subject on A or A subject on B | 403 | Active session, unauthorized target |
| A after session deletion | 403 | Authenticated token, inactive session |
| A on B immediately before outage | 403 | Active session established for the outage test |
| A on A during an issuer pause | 503 | Introspection unavailable |
| Same A token after recovery | 201 | One handler, one store open, order and outbox committed together |

Every denial left the handler count and store attempts at zero. An independent SQL read matched bootstrap after each denial. The role preflight runs once before readiness. The API listener closed before publishing. Across eight phases, 21 checkpoints and three graceful broker restarts, the worker denied the wrong tenant and the revoked session. After redelivery A had stock 8, revision one and one inbox row. B stayed at stock 20 and revision zero. Both queue counters ended at zero.

The [initial PR build](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49821095209) passed on hosted Linux. Local WSL stopped before API readiness. A diagnostic build exposed a certificate chain error during Kestrel startup. Both self-signed certificates used the same subject. The correction gives the order API a separate subject and retains the loopback IP SAN and TLS verification. Ten offline controller tests passed on Linux. Native Windows Python rejected pipe polling with WinError 10038. Use Linux for this controller.

The [retained report](../evidence/orders-1216/live-api.json) comes from [main replay](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49822805175). The [corrected PR replay](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49822238268), local Linux and main results matched after accounting for the temporary PR integration revision and excluding host, Docker version and execution binary hashes. Source hashes and cleanup receipts matched. The [PR isolation checks](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49822238113) and [main isolation checks](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49822804831) also passed.

The later corpus change did not trigger the replay workflow. A separate clean Linux run of the ten controller tests and the full live API scenario at Samples `15e60d68ad7e99209019c495818cfa6289a64bae` passed. The same retained fields, including replay source hashes, matched after excluding the Samples revision.

## Embeddings and retrieval preparation, #16 and #17

[Samples #16](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/16) merged at `15e60d68ad7e99209019c495818cfa6289a64bae`. Follow the [corpus commands](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/15e60d68ad7e99209019c495818cfa6289a64bae/ai-retrieval/corpus) and [local embedding instructions](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/15e60d68ad7e99209019c495818cfa6289a64bae/ai-retrieval/embedding). Eight corpus and eleven adapter tests passed on Windows and Linux. The [PR](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49822912179) and [main](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49823221716) repeated the offline suite and the independent isolation jobs.

- The [candidate manifest](../evidence/orders-1216/manifest.json) identifies 1,000 documents across ten tenants, 2,000 passages, 200 cases and 100 negative controls with separate labels. The local, PR and main manifest bytes matched SHA-256 `84958df3fc4110828d3914ec0ca7109e89a2ee7fa66ae99ed0103f9c5fde001d`.
- The [local tokenizer check](../evidence/orders-1216/tokenizer.json) reconstructed each document from two passages with exactly 32 overlapping tokens. English passages had 48–60 tokens and Thai passages 59–99.
- The [server parity check](../evidence/orders-1216/parity.json) compared individual token IDs against the batch reference for 2,000 passages and 300 rendered prompts including negatives. This step used tokenization only.
- The [local embedding smoke](../evidence/orders-1216/embedding.json) used pinned llama.cpp and Qwen3-Embedding-0.6B Q8_0. Two documents and two queries in Thai and English produced distinct finite normalized 1,024-dimensional vectors. The adapter accepted a 256-token document, rejected 257 tokens and rejected a query exceeding the limit after rendering. The clean checkout reproduced the first report byte for byte. Hosted jobs used no model weights.

## Reading the retained evidence

The retained JSON separates input names from their SHA-256 values. The replay report lists 26 `source_files` records with `path` and `sha256`. Rebuilding the original `source` map matched the hosted report after the exclusions above. Each digest was also verified against the corresponding Samples Git blob.

The manifest, tokenizer and parity files are formatted copies. Restore each top-level digest field from the `field` and `sha256` pairs in `digests`, then remove the array. The following Python reconstructs the original bytes for all three reports. The manifest digest above refers to the original CI artifact.

```python
import hashlib
import json
from pathlib import Path

for name in ("manifest", "tokenizer", "parity"):
    path = Path("internal/evidence/orders-1216") / f"{name}.json"
    record = json.loads(path.read_bytes())
    record.update({item["field"]: item["sha256"] for item in record.pop("digests")})
    separators = (",", ":") if name == "manifest" else None
    text = json.dumps(record, ensure_ascii=False, sort_keys=True, separators=separators)
    print(name, hashlib.sha256((text + "\n").encode("utf-8")).hexdigest())
```

## Scope and next steps

The API still relies on fixture membership, a fixed order and synthetic publisher and verification authority. Response loss, retries, multi-node failures and throughput remain open. The [previous Qdrant test](2026-12-15-live-worker-and-qdrant.md) used fixed vectors. A joined provider test, bilingual human review, template freeze and the [evaluation protocol](../validation/ai-retrieval-workload.md) remain open. No recall, model quality, provider parity, production readiness or person-hours are inferred. Project 4 moves [#16](../../tasks/16.md) to In Progress. Existing milestones and test and benchmark gates remain unchanged.
