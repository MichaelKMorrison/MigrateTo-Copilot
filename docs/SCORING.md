# How scoring works

Every user starts at **0**. Each rule they meet over the lookback period (90 days by default) adds points, because it shows reliance on a Claude capability that may not carry over to Microsoft 365 Copilot. The total sets the recommendation:

| Tier | Default score | Meaning |
|---|---|---|
| **Move** | 0–1, or inactive | Mostly chat or Office-app use, which Copilot overlaps with. Low risk to move. |
| **Review** | 2–4 | Uses some Claude-only features. Ask the user before deciding. |
| **Keep** | 5+ | Depends on Claude for development, agent work or similar. |

**Inactive** means fewer than `inactiveMaxMessages` (10) messages and no Claude Code or Cowork sessions. Inactive users are always **Move**: there's no usage to lose.

## Default rules

| Rule | Metric | At least | Points |
|---|---|---|---|
| Claude Code | `derived.code_sessions` | 3 | 5 |
| Cowork | `derived.cowork_sessions` | 3 | 4 |
| Claude Science | `derived.science_sessions` | 1 | 4 |
| Claude Design | `derived.design_sessions` | 3 | 3 |
| Skills | `derived.distinct_skills` | 2 | 2 |
| Connectors | `derived.distinct_connectors` | 2 | 2 |
| Plugins | `derived.distinct_plugins` | 1 | 1 |
| Projects | `derived.projects_used` | 3 | 2 |
| Artifacts | `derived.artifacts` | 10 | 1 |
| Heavy chat | `derived.chat_messages` | 1000 | 1 |

Any one of Claude Code, Cowork or Science is enough for Keep or Review on its own. Lighter signals (skills, connectors, Projects) add up.

These are starting points. Change them in `MigrateToCopilot.settings.json` to fit each customer. For example, raise Connectors to 4 points if that customer's analysts depend on data connectors.

## Licensing opportunity

When license data is provided, each user also gets an opportunity:

| Opportunity | When |
|---|---|
| Copilot license candidate | Move, and no Copilot license yet |
| Has Copilot: Claude seat can likely go | Move, and already licensed for Copilot |
| Review with user | Review |
| Keep on Claude | Keep, no Copilot license |
| Uses both: keep Claude | Keep, has Copilot and used it in the last 30 days (or usage unknown) |
| Copilot unused: consider reclaiming it | Keep, has Copilot but hasn't used it in the last 30 days of the period |
| Not found in Microsoft 365 | No account with that email |
| M365 account disabled | Account is blocked from signing in |

## Savings estimate

Shown only when you enter monthly seat costs.

- **Claude seats freed** = Move users classed as *Copilot license candidate* or *Has Copilot*
- **Copilot licenses to buy** = candidates without Copilot, minus unassigned Copilot seats
- **Net monthly change** = seats freed × Claude cost − licenses to buy × Copilot cost + unused Copilot licenses × Copilot cost

It's a planning estimate, not a quote. Seat-based and usage-based pricing differ by contract.

## Metrics you can use in rules

Any numeric field from the Analytics API rollup can be used by its dotted path, for example `cowork_metrics.dispatch_turn_count` or `office_metrics.excel.message_count`. Fields Anthropic adds later work too, with no code change.

The tool also computes these combined metrics:

| Metric | Definition |
|---|---|
| `derived.chat_messages` | `chat_metrics.message_count` |
| `derived.chat_conversations` | `chat_metrics.distinct_conversation_count` |
| `derived.code_sessions` | `claude_code_metrics.core_metrics.distinct_session_count` |
| `derived.code_commits` | `claude_code_metrics.core_metrics.commit_count` |
| `derived.code_pull_requests` | `claude_code_metrics.core_metrics.pull_request_count` |
| `derived.code_lines_added` | `claude_code_metrics.core_metrics.lines_of_code.added_count` |
| `derived.cowork_sessions` | `cowork_metrics.distinct_session_count` |
| `derived.cowork_actions` | `cowork_metrics.action_count` |
| `derived.cowork_messages` | `cowork_metrics.message_count` |
| `derived.design_sessions` | `design_metrics.distinct_session_count` |
| `derived.science_sessions` | `science_metrics.distinct_session_count` |
| `derived.office_sessions` | Sum of `distinct_session_count` across Excel, Outlook, PowerPoint and Word |
| `derived.office_messages` | Sum of `message_count` across the four Office apps |
| `derived.distinct_skills` | Distinct skills in chat + Cowork + Office |
| `derived.distinct_connectors` | Distinct connectors in chat + Cowork + Office |
| `derived.distinct_plugins` | `cowork_metrics.distinct_plugins_used_count` |
| `derived.projects_used` | `chat_metrics.distinct_projects_used_count` |
| `derived.artifacts` | Chat artifacts + Cowork artifacts |
| `derived.web_searches` | `web_search_count` |
| `derived.total_messages` | Chat + Cowork + Design + Office + Science messages |
| `derived.total_sessions` | Code + Cowork + Design + Science + Office sessions |

## Activity level and primary use

- **Activity level:** messages plus 20 per Code, Cowork, Design or Science session. Light ≤ 200, Moderate ≤ 1,000, Heavy above. Change these under `tiers`.
- **Mainly uses:** whichever of Chat, Claude Code, Cowork, Office add-ins, Design or Science carries the most weight (sessions count as 20 messages).
