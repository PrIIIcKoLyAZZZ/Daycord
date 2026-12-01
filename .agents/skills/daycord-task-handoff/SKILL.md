---
name: daycord-task-handoff
description: Start, resume, or hand off a Daycord task using Git state, relevant project notes, scoped verification, and a review report for the project lead.
---

# Daycord Task Handoff

1. For a new task, capture its ID if supplied, objective, acceptance criteria, and boundaries. For a resumed task, recover those details from the prior handoff and reconcile its branch, SHA, changes, and open checks with the current workspace.
2. Apply the Git and verification rules in root AGENTS.md. Compare staged, unstaged, and untracked changes with the initial status and any prior handoff.
3. When more context is needed, use the prior handoff, Git state, and relevant notes from the [project knowledge index](../../../docs/ai/README.md). Verify implementation details with targeted source reads.
4. Confirm which files and behaviors are in scope. Record failures and outside-scope findings with enough evidence for follow-up.
5. Keep task status, pending checks, temporary debugging results, and full reports in the handoff. Update project notes only when durable knowledge changes. Follow the [maintenance guidance](../../../docs/ai/memory-maintenance.md).
6. Inspect the final diff and prepare the handoff below. Deliver it to the project lead through the agreed review channel. Use the current conversation if no external delivery was authorized. Leave acceptance to the reviewer and stop before starting another task.

## Review report

- Task ID or “not supplied”
- Branch and current HEAD SHA, with working-tree status
- Implemented changes and changed files
- Checks actually run and their results
- Known defects, verification limits, and outside-scope findings
- Readiness for review and any acceptance blockers
