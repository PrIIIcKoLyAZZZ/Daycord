---
name: daycord-ui-design
description: Design, redesign, critique, audit, and polish Daycord desktop interfaces with distinctive product-specific visual design, functional UX, accessibility, purposeful motion, and consistent light and dark themes. Use for new screens, components, layouts, visual improvements, or generic AI-looking UI.
---

# Daycord UI Design

Create interfaces that feel intentionally designed for Daycord,
not assembled from generic AI-generated dashboard patterns.

## Activation

Use this Skill for visual design, UX, composition, new screens,
interaction design, visual critique, and meaningful UI polish.

Do not load it for backend work, simple binding fixes, or
behavior-preserving style extraction unless design decisions
are actually required.

Explicit invocation supports design, critique, and polish.

Critique is read-only unless implementation is requested.
If the task has no identifiable target, ask for the target.
Otherwise proceed without requiring a design questionnaire.

## 1. Understand the product

Read root DESIGN.md once for the current design task.

Inspect the affected view and only the relevant neighboring
components, styles, theme resources, and interaction behavior.

Identify:
- The user's primary goal.
- The most frequent interaction.
- Information needed to complete the task.
- Primary and secondary actions.
- Relevant constraints, states, and existing conventions.

Do not invent a new visual identity when an established one exists.

## 2. Choose a deliberate design direction

Decide how the interface should support its specific workflow.

Use hierarchy, composition, spacing, typography, and interaction
to express that direction.

For substantial redesigns, evaluate two meaningfully different
layout approaches internally and choose the stronger one.

Do not generate multiple variants for trivial changes.

Distinctiveness should come from product-specific structure
and thoughtful interaction, not decoration for its own sake.

Operational interfaces should feel precise, calm, and efficient.

Explain meaningful design decisions briefly when handing off
the result.

## 3. Avoid generic AI aesthetics

Apply the anti-pattern guidance in DESIGN.md.

Before adding a container, card, border, badge, icon, effect,
or heading, determine what functional purpose it serves.

Prefer removing unnecessary visual elements over adding more
decoration to make a weak composition feel complete.

Avoid fashionable design patterns that do not improve the task.

Do not treat every conventional pattern as undesirable.
Familiar desktop interactions often provide better usability
than novel alternatives.

Do not imitate another product's entire visual identity.

## 4. Design for real content and interaction

Consider realistic task names, dates, durations, notes,
long Russian and English labels, and different content sizes.

Design the relevant normal, empty, loading, error, disabled,
selected, hover, pressed, and keyboard-focus states.

Keep important information visible and actions discoverable.

Avoid visual changes that alter task semantics or hide useful
functionality.

Preserve input, selection, drafts, navigation context,
and keyboard accessibility.

Do not add charts, statistics, animations, or controls without
a concrete use case.

## 5. Implement in Avalonia

When implementing AXAML changes, also apply the
daycord-ui-refactor Skill.

Use the existing Daycord resource and component system.

Preserve FluentTheme, semantic DynamicResource references,
compiled bindings, localization, and MVVM boundaries.

Check the project's actual Avalonia version before using
framework-specific APIs.

Do not introduce browser CSS, JavaScript animation libraries,
web components, or mobile-specific patterns.

Do not add dependencies, icon libraries, fonts, or a new
control framework without a concrete requirement and approval.

Share components and styles by semantic responsibility,
not superficial visual similarity.

Do not expand the authorized task into a global restyling.

## 6. Visual quality gate

Inspect the running interface when possible.

Evaluate:
- Can the user immediately understand the screen's purpose?
- Is the primary action clear?
- Is the information hierarchy coherent?
- Are related elements visually grouped?
- Is space used efficiently?
- Are alignment and control proportions consistent?
- Does the UI look like Daycord rather than a generic template?
- Are Light and Dark both readable?
- Does English and Russian content fit?
- Are focus, selection, and validation distinguishable?
- Does motion communicate something useful?
- Is the interface usable at applicable window sizes?

Use actual screenshots or rendered UI evidence when available.

Check foreground/background contrast for affected text and
interactive states. Aim for at least 4.5:1 for ordinary text
and 3:1 for large text and relevant non-text controls.

Fix concrete problems inside the authorized scope.

Batch visual corrections instead of repeatedly inspecting
the same unchanged screen.

A successful build does not prove visual quality.

If visual execution is unavailable, report static analysis
and the exact manual checks still required. Never claim that
unobserved screenshots or interactions were verified.

## 7. Critique and delivery

For critique, identify specific issues with concrete effects
on readability, usability, consistency, or interaction.

Distinguish:
- Functional and accessibility defects.
- Visual hierarchy or composition problems.
- Optional polish opportunities.
- Subjective preferences.

Prioritize concrete problems over personal stylistic opinions.

Do not redesign a screen merely because it looks conventional.

For implementation, report:
- Design direction and main decisions.
- Changed files.
- Reused components and resources.
- Actual build and visual checks.
- Remaining limitations.

Keep the report concise.

## 8. Context efficiency

Read DESIGN.md once per task.

Inspect only affected surfaces and relevant technical references.

Do not load external design catalogs by default.

Use external references only when the current problem benefits
from them. Verify framework-specific advice against the
project's installed version and official documentation.

Prefer existing project knowledge over repeated research.

Do not generate unnecessary mockups or design-system documents.

Preserve correctness and visual quality over token savings.