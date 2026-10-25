# .agents/ — AI Agent Operational Infrastructure

This directory contains the operational guidelines, state tracking, handoff records, task templates, and domain-specific skills for AI agents developing SwitchCast.

---

## Directory Structure

```
.agents/
|-- README.md            # This index file
|-- PROJECT_STATE.md     # Slim active digest (<120 lines) of project state and guardrails
|-- HANDOFF.md           # Single-task inter-agent handoff record
|-- CHANGELOG.md         # Active development changelog (recent entries; see docs/archive/)
|-- TASK_TEMPLATE.md     # Standardized structure for task definition and execution
|
|-- skills/              # Specialized domain skill guides for agents
    |-- switchcast-architect/
    |   |-- SKILL.md     # System architecture, domain boundaries, ADR governance
    |-- switchcast-winui/
    |   |-- SKILL.md     # WinUI 3, XAML, MVVM, UI thread, theming
    |-- switchcast-capture/
    |   |-- SKILL.md     # Windows.Graphics.Capture, D3D11, Frame pipelines
    |-- switchcast-security/
    |   |-- SKILL.md     # Privacy, frame boundary safety, threat model
    |-- switchcast-qa/
    |   |-- SKILL.md     # 5-level test strategy, regression prevention
    |-- switchcast-release/
    |   |-- SKILL.md     # Packaging, reproducible builds, release gating

Historical archives:
docs/archive/
|-- PROJECT_STATE_HISTORY_2026-10.md # Historical functionality log archive
|-- CHANGELOG_ARCHIVE_2026-10.md     # Older changelog entries archive
```

---

## Agent Usage Rules

1. **State Ownership**: Any agent executing a task MUST check [AGENTS.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/AGENTS.md), [HANDOFF.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/HANDOFF.md), and the slim [PROJECT_STATE.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/PROJECT_STATE.md) digest before making code edits.
2. **Post-Task Updates**: Upon task completion or handoff, the agent MUST update:
   - [PROJECT_STATE.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/PROJECT_STATE.md) (Replace content, keep <120 lines, update Verified-after-commit)
   - [HANDOFF.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/HANDOFF.md) (Overwrite with detailed report of what was changed and verified)
   - [CHANGELOG.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/CHANGELOG.md) (Prepend concise entry under [Unreleased], ~15 lines max)
3. **Skill Activation**: Before engaging in architectural, UI, capture, security, QA, or build tasks, agents must load and follow the corresponding `SKILL.md` file.
