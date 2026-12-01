# Daycord Design System

## Product identity

Daycord is an offline-first desktop workspace for organizing
tasks, planning time, recording actual work, and reporting.

Its interface should feel like a carefully crafted professional
instrument, not a website, marketing dashboard, or generic
AI-generated application.

Design direction: Warm Precision.

Personality:
- Calm, purposeful, and professional.
- Warm without being playful or decorative.
- Compact without being crowded.
- Distinctive without sacrificing familiar interaction patterns.
- Visually consistent across Windows and macOS.

The user's work is the primary content. The interface supports it.

## Visual identity

Preserve the existing warm neutral palette and amber accent.

The authoritative color source is:
src/Daycord.Desktop/Themes/Palette.axaml

| Resource | Light | Dark |
|---|---|---|
| Background | #F8F7F4 | #191918 |
| Surface | #FFFFFF | #262522 |
| PrimaryText | #292825 | #F2EFE9 |
| SecondaryText | #79766F | #AAA7A0 |
| Accent | #BF8533 | #E8AD58 |
| SidebarSelectedBackground | #F6E9D7 | #3C3225 |
| SidebarSelectedHoverBackground | #F0DAB8 | #493924 |

These values document the current palette, not a separate
resource implementation. Palette.axaml remains authoritative.

Use semantic theme resources rather than hardcoded colors.

Accent communicates selection, primary actions, focus, or
meaningful emphasis. Do not apply it to every visible element.

Do not assume the accent is accessible as foreground text
or as a button background. Verify actual contrast in both themes.

Preserve the visual identity when correcting contrast problems.

## Typography

Use the existing application typography and platform-compatible
font configuration.

Create hierarchy using size, weight, alignment, spacing, and
semantic text colors.

Prefer:
- Compact labels and metadata.
- Readable body text.
- Clear section headings.
- Semibold emphasis where appropriate.
- Aligned numeric values in time records and reports.

Avoid:
- Oversized dashboard headlines.
- Decorative typography in operational screens.
- Excessive bold text.
- Tiny low-contrast labels.
- Monospace fonts for ordinary interface copy.

Existing font sizes are starting points, not rigid constraints.
Improve readability when the task requires it.

Do not introduce a new font family without a justified need.

## Layout and density

Daycord is a desktop-first application.

Use the available workspace efficiently. Design for repeated,
daily interactions rather than a single impressive screenshot.

Preserve a predictable navigation structure.

Prefer aligned rows, coherent groups, deliberate whitespace,
and layouts that follow the user's workflow.

Use a surface, border, divider, or card only when it expresses
a meaningful relationship or interaction boundary.

Do not wrap every item in an independent card.

Avoid unnecessary nested containers and repeated section headings.

Use existing component dimensions as a starting point:

- Ordinary control corner radii: approximately 6–8 DIPs.
- Grouped surfaces: approximately 9–10 DIPs.
- Frequent controls: approximately 32–40 DIPs high.
- Sidebar navigation: approximately 42 DIPs high.

These are observed conventions, not universal requirements.
Accessibility and functional needs take precedence.

Check available window sizes, including the current minimum
main window size and high-DPI displays.

Do not redesign unrelated screens during a scoped task.

## Surface-specific design

### Home

Prioritize today's work and actionable information.

Show meaningful summaries without converting the entire screen
into a grid of decorative statistics cards.

Make relevant task details accessible directly from summaries.

### Tasks

Prioritize fast scanning, searching, filtering, and navigation.

Prefer structured rows and aligned data over independent cards.

Keep task names, identifiers, statuses, and dates distinguishable.

Preserve selection, focus, sorting, and keyboard navigation.

### Quick Task

Optimize for fast task capture and minimal interruption.

Keep essential inputs immediately accessible.

Use progressive disclosure for secondary options when appropriate.

Do not duplicate the full task editor inside Quick Task.

### Task Details

Organize editing around the task and its related work.

Keep planned and actual work distinguishable.

Keep primary actions predictable.

Preserve drafts, input values, and editing context.

### Calendar

Time and dates define the composition.

Preserve readable calendar geometry and distinguish today,
selection, adjacent-month dates, and actual task content.

Avoid visual treatments that obscure date information.

Reuse the shared Daycord calendar when its semantics match.

### Reports

Prioritize accurate comparison, readable totals, and efficient
configuration.

Align numeric values and preserve meaningful units.

Do not add charts or summary metrics without a useful question
they answer.

### Settings

Group controls by related preferences.

Keep labels, descriptions, and inputs visually connected.

Do not repeat descriptions or display redundant success feedback
when a preference change is already immediately observable.

Backup and recovery operations require clear consequences,
explicit actions, and truthful status feedback.

## Icons and controls

Reuse existing icon language and established control patterns.

Keep icon proportions, stroke weights, optical alignment, and
interactive target sizes consistent.

Use icons for recognizable actions. Give ambiguous icon-only
actions accessible names and localized tooltips.

Do not use emoji as interface icons.

Preserve meaningful text labels where an icon alone is unclear.

Do not replace familiar controls with novel interactions merely
to make the interface look different.

## Motion

Motion communicates state, navigation, hierarchy, and feedback.

Preserve Daycord's established subtle navigation character,
including existing icon animations where appropriate.

Prefer short, purposeful transitions. Typical existing animations
are in the 150–450 ms range.

Do not animate every visible element.

Avoid perpetual motion, excessive bounce, unnecessary blur,
and transitions that delay ordinary work.

Preserve focus and input during animations.

Avoid layout shifts caused by changing borders, control sizes,
or visual states.

Provide reduced-motion behavior where supported by the
application and framework.

## Interaction states

Consider the relevant states of each affected component:

- Normal.
- Hover.
- Pressed.
- Keyboard focus.
- Selected.
- Disabled.
- Loading.
- Empty.
- Invalid.
- Error.

Focus must be visible and distinguishable from selection.

Do not communicate critical information using color alone.

Keep validation messages near the relevant input.

Preserve user work when operations fail or are interrupted.

Destructive operations must have clear consequences and
appropriate confirmation.

## Themes and localization

Treat Light and Dark as equally important designs.

System appearance must continue to follow existing application
behavior.

Use the same semantic structure in both themes rather than
blindly inverting colors.

Support English and Russian.

Allow for differences in text length without unnecessary
clipping, resizing, or broken alignment.

Respect existing keyboard conventions on Windows and macOS.

## Anti-patterns

Avoid generic AI-generated interface patterns unless justified
by a concrete product requirement:

- Decorative bento grids.
- Cards nested inside cards.
- Unnecessary gradient text.
- Default glassmorphism.
- Excessive shadows and glow effects.
- Large rounded containers everywhere.
- Gratuitous pill-shaped labels.
- Unrelated accent colors.
- Oversized hero metrics.
- Marketing-style headings and copy.
- Decorative illustrations in operational screens.
- Excessive separators and outlines.
- Repeating the same information in multiple components.
- Arbitrary asymmetry used only to look original.
- Web or mobile layouts copied into desktop workflows.

These are design defaults, not absolute bans.

Existing functional patterns, including the sidebar selection
indicator and purposeful modal effects, are not defects solely
because they resemble a generic anti-pattern.

## Design decisions

Do not replace an established design decision simply because
a third-party design guide recommends something different.

A purposeful exception is acceptable when it improves a specific
workflow, readability, accessibility, or product character.

Document durable, maintainer-approved design decisions here.

Keep technical implementation guidance in the existing UI
conventions and daycord-ui-refactor Skill.

A change to this document does not authorize an application-wide
redesign or modification of unrelated screens.