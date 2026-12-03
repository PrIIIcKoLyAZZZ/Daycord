---
name: daycord-task-handoff
description: Start, resume, or hand off a Daycord task using Git state, relevant project notes, scoped verification, commit completeness checks, and a review report for the project lead.
---

# Daycord Task Handoff

## Task Workflow

1. For a new task, capture its ID if supplied, objective,
   acceptance criteria, and boundaries. For a resumed task,
   recover those details from the prior handoff and reconcile
   its branch, SHA, changes, and open checks with the current
   workspace.

2. Apply the Git and verification rules in root AGENTS.md.
   Compare staged, unstaged, and untracked changes with the
   initial status and any prior handoff.

3. When more context is needed, use the prior handoff, Git
   state, and relevant notes from the
   [project knowledge index](../../../docs/ai/README.md).
   Verify implementation details with targeted source reads.

4. Confirm which files and behaviors are in scope.
   Record failures and outside-scope findings with enough
   evidence for follow-up.

5. Keep task status, pending checks, temporary debugging
   results, and full reports in the handoff. Update project
   notes only when durable knowledge changes. Follow the
   [maintenance guidance](../../../docs/ai/memory-maintenance.md).

6. Inspect the final changes and apply the Git completeness
   and delivery verification rules below.

7. Prepare the handoff and deliver it to the project lead
   through the agreed review channel. Use the current
   conversation if no external delivery was authorized.
   Leave acceptance to the reviewer and stop before
   starting another task.

## Git Completeness and Delivery Verification

### Working Tree

Before every Implementation Handoff, run all of the following
commands after staging the new implementation files as described
below:

```bash
git branch --show-current
git rev-parse HEAD
git status
git status --short --untracked-files=all
git diff HEAD --name-status
git diff HEAD --stat
git diff HEAD --check
git diff --cached --check
```

To review the complete staged and unstaged diff against the current
HEAD, run:

```bash
git --no-pager diff HEAD
```

This diff does not include untracked files. Inspect those separately.

A successful local build does not prove that all files
required by the implementation are tracked or included
in the intended commit.

Identify and inspect all new files belonging to the task,
including:

- Source files.
- Application models and contracts.
- UI components and ViewModels.
- Localization resources.
- Database migrations.
- Project configuration files.
- Documentation and Skills.

Inspect the contents of relevant untracked files directly.

If an expected file is missing from Git status, check
whether it is ignored:

```bash
git check-ignore -v -- <file>
```

Do not force-add ignored files without understanding
the applicable ignore rule.

Distinguish task-related files from unrelated changes,
generated artifacts, and local configuration.

### Staging Verification

Authorization to implement a task includes staging new files you
created for that task. Before handing the implementation off for
review, stage those files with explicit paths:

```bash
git add -- <explicit-file-paths>
```

Do not ask for separate authorization to stage these new files.
Keep existing modified files unstaged as appropriate until
authorized commit preparation. Preserve unrelated staged and
unstaged changes. Exclude unrelated files and changes, user data,
secrets, local configuration, and generated build artifacts.
Never use blanket staging commands such as `git add .` or
`git add -A`.

Verify that the new implementation files appear in the index.
If a required file must remain untracked, report its path and the
specific technical reason in the handoff.

When preparing an authorized commit, stage only the remaining
changes intended for that commit, using explicit paths.

Inspect the staged changes:

```bash
git diff --cached --name-status
git diff --cached --stat
git diff --cached --check
git status --short --untracked-files=all
```

Compare the staged file list with the actual implementation
and the expected task file list.

Verify that every new file required by the implementation
is included in the intended commit.

Check that required modifications to existing files are
not accidentally left unstaged.

Do not treat the commit as complete if required files
or changes remain outside the intended commit.

Preserve unrelated staged and unstaged changes.

Commit, push, or merge only with explicit authorization,
as required by AGENTS.md.

### Committed Changes

After an authorized commit, verify its actual contents:

```bash
git show --name-status --format=fuller HEAD
git status --short --untracked-files=all
```

For newly introduced files, verify that they exist
in the intended commit:

```bash
git cat-file -e "HEAD:<repository-relative-path>"
```

When reviewing a Pull Request, inspect the complete change
set against its actual target branch and verify the
specific PR head SHA.

Do not assume that a successful working-tree build proves
that the committed revision can be built independently.

Distinguish between:

- Changes present in the working tree.
- Changes included in the Git index.
- Changes included in a commit.
- Changes published to the remote repository.

Do not claim that a commit or push was completed
without verifying the corresponding Git state.

### Build and CI Verification

For functional changes, run the applicable build
and technical checks according to AGENTS.md and
the project testing guidance.

Record the exact verification scope, including whether
the build used:

- The current working tree.
- A clean checkout of a committed revision.
- A CI checkout of the Pull Request head.

A working-tree build is valid implementation evidence
but is not proof of commit completeness.

For Pull Requests with required CI checks, confirm that
those checks passed for the current PR head before
reporting the PR as ready to merge.

A successful check for an older commit does not establish
that the current PR head is valid.

If CI reports missing source files or unresolved types,
first compare the committed file set with the local
implementation before proposing code changes.

If committed-revision verification is needed and CI
is unavailable, use an isolated checkout or worktree
when authorized and practical.

Do not disturb the current working tree or user data
to perform this verification.

Do not repeat successful checks without a relevant change
or a concrete verification reason.

Documentation-only changes do not require an application
build unless project rules or the affected artifacts
make one necessary.

### Delivery Readiness

Distinguish implementation readiness, reviewer acceptance,
commit completeness, and merge readiness.

A task may be functionally complete and accepted while
its Pull Request remains blocked by incomplete commits,
failed CI, or unresolved blocking review findings.

Do not report a task as ready to merge when:

- Required implementation files are missing from the
  published revision.
- Required CI checks have failed or remain pending.
- Blocking review findings remain unresolved.
- Required delivery verification is incomplete.

If verification cannot be performed, report the limitation
instead of assuming a successful result.

## Review Report

Include:

- Task ID or "not supplied".
- Branch and current HEAD SHA.
- For each Implementation Handoff, include the actual output of
  `git status --short --untracked-files=all` and `git diff HEAD --stat`
  in the report, including when either command has no output.
- Implemented changes and changed files.
- New files, including their tracking and staging status
  where applicable.
- Commit completeness and publication status.
- Checks actually run, their scope, and their results.
- CI status for the current PR head, if applicable.
- Known defects, verification limits, and outside-scope
  findings.
- Reviewer acceptance status, if confirmed.
- Readiness for review and any acceptance blockers.
- Merge readiness, if applicable.
- Recommended commit message, when relevant.

Keep the report concise.

Omit sections that do not apply to the current task.
Do not invent verification results or perform unauthorized
Git operations.
