# 2026-12-14 #20 CLI configuration section guidance

## Changed files

The [portable CLI guide](../../public/guides/experimental-portable-cli.md#fix-a-missing-configuration-section) explains the exact top-level `Cehpalon` key and how to retry validation. The [Small API guide](../../public/guides/experimental-small-api-cli.md) links to those instructions. The memory index links this handoff.

## Validation

Independent Engine review and QA round 2 covered the fixed `CFG_SECTION` message for missing and wrong-case keys with the default, explicit portable, and Small API profiles. The checks verified exit 2, empty stdout, one JSON stderr line, redaction, and unchanged input bytes. Windows W1 passed 1,837 checks and Ubuntu WSL2 W1 passed 1,834 at the same Engine candidate. The three extra Windows checks cover Windows-specific paths. Round 1 remains blocked in the workflow evidence. See [Engine #20](https://github.com/Cephalon-Labs/Cehpalon-Engine/issues/20) for tracking.

## Assumptions and limits

This guidance applies to the candidate's experimental source-checkout CLI. QA establishes local functional evidence for this error only. M0, the #11 dependency, and the original benchmark and variance gates still apply.

## Next work

Before merge, obtain independent Docs diff and validation passes plus applicable CI for the exact candidates. A changed head requires fresh checks. Record merged Engine revisions in Step 7.
