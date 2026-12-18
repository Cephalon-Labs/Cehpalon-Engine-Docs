# Issue 18: Generic Host sequential stop fixture

[Engine PR #98](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/98) merged the test-only Generic Host fixture at `21ff0824b40870a0752687234c709225d052353c`. The reviewed head was `cd2d8fbe9bac35cb45594026b85aef7e4209658d`. See [the issue mirror](../../tasks/18.md) for exact test evidence and provenance.

The forward-order fixture observes both completion and the success point before the Worker stop hook. The reversed registration intentionally observes zero/zero and fails the ordering assertion. The fixture does not establish production Worker/broker behavior, concurrent stop, Samples E2E, or the ADR-0057 Lane O budget. Issue #18 remains open at M0; do not infer that the broader work is complete.

The delivery was a scoped manual pilot, not evidence of automatic n8n dispatch. The next delivery should track automatic selection and worker acceptance separately from manual CI and merge evidence.

The merge initially triggered GitHub's closing reference for the parent. The issue was reopened and the Project status remained In Progress. For future partial deliveries, use only a plain evidence link and query GitHub's closing issue references before merge; stop if a parent that must remain open appears there.
