# Architecture Decision Records

One ADR per decision in `docs/adr/NNN-short-title.md`. Status starts as Proposed, becomes Accepted only with evidence, and is superseded rather than deleted.

Android + iOS only is fixed by the owner (ADR-001); other decisions may be revised with evidence and owner impact noted.

## Index

| ADR | Title | Status |
|---|---|---|
| ADR-001 | Mobile-only targets and engine (Android + iOS, Unity 6 LTS + URP) | Proposed |
| ADR-002 | Suspension: WheelCollider vs custom raycast | Proposed |
| ADR-003 | Touch input UX | Proposed |
| ADR-004 | Asset budget and quality policy | Proposed |
| ADR-005 | Rendering API and graphics settings per platform | Accepted (baseline) |
| ADR-006 | Local persistence, save versioning and lifecycle | Proposed |
| ADR-007 | Build, signing and release pipeline | Accepted (baseline) |

## Template

```markdown
# ADR-NNN: Title

- Status: Proposed | Accepted | Superseded by ADR-NNN
- Date: YYYY-MM-DD

## Context
What problem or constraint forces a decision.

## Options
Listed alternatives with trade-offs.

## Decision
What was chosen and the scope it applies to.

## Rationale
Why this option, tied to constraints, budgets and evidence.

## Consequences
Costs, risks, follow-up work and what becomes harder.

## Evidence
Measured results, links to logs/captures/tests or verified primary sources. "None yet" if Proposed.

## Reversal conditions
What evidence or threshold would reopen this decision.
```
