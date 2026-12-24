# 严父 DRAF · AI Operations Map (English)

> This is a map. Receiving it does not mean you accepted a ticket, were given authority, or that work was accepted.
> Read the user's request first, then look at the current task's roles and tickets. If something conflicts, is missing, or is out of scope, say so and stop at that step.

> **Language note:** The workspace protocol — directory names, field names, the `派:` header and the `东西在哪：` line — is **Chinese** and must be written exactly as shown. This page is the English *explanation*; `DRAF.exe guide` still prints the Chinese map.

## Locate first, then act

- Locate the task root from the “call the Lead” command (叫主管) or a ticket path. The root should contain `readme.md` and `ledger.md`. If you are given only a workspace, read `index.md`. If there are several candidate tasks, ask the user — do not pick by latest modification time.
- Read `readme.md` to confirm your role and scope; read `ledger.md` for progress; then check the actual files in your own slot.
- The auto-generated ledger sections and hidden state files are maintained by the program. Do not hand-edit them.
- If the user only asks for progress, stay read-only. If you cannot see the task directory, say which path or permission is missing; do not create a same-named task somewhere else. For old-format tasks, follow that task's own instructions.

## Hand-off by role

1. **Lead (主管)** — if you only received an appointment command, wait for requirements. Once the user authorizes dispatching: one ticket = one number + one assignee. First line `派: <who dispatched>`; then goal, materials, boundaries, deliverables, acceptance method. Put it into `agents\<code>\inbox\`. Give the user a ready-to-forward line: `读工单：<full local ticket path>，按它干。` (replace the placeholder before sending).
2. **Worker (执行员)** — first check the assignee, the ticket number and whether it is a duplicate. When you actually start, move the ticket into your own `inbox\在做\`, **or** write `inbox\<number>.claim` — pick one. Deliverables go under `产出\<number>\` in the task root.
3. On delivery, write a receipt with the same number into your `outbox\`: what you did, anything special, the time, and where the deliverables are — plus verification evidence and what you did not verify. Put `东西在哪：` (Where) followed by a real absolute path on its own line. A reachable, non-empty file does not mean the quality is good.
4. **Lead** — when a receipt comes back, compare it with the original ticket and the real artifacts and review independently. Explicitly list what passed, what failed and what you could not verify. Do not report "pass" without evidence, and do not confirm on the user's behalf.

## Reading the board

- 「进行中」 (In progress) contains 待执行 (queued) and 执行中 (active).
- 「要看一下」 (Issues) is where anomalies show up. 「待转告」 (To hand off) lists only completed tickets.
- If you cannot find something: clear the search, switch to All, and confirm the current task.
- Single-click an address copies it; double-click a row opens its location; right-click a ticket for available actions.
- 「叫主管」 copies the command and tries to bring the client window to the front. The user still has to pick the right conversation and send it.
- Right-clicking a completed ticket allows 「转告主管」 (hand off to Lead). A successful copy may already be recorded as 「已提交」 (submitted) — that does not prove the message was delivered. 「已处理」 (handled) records the user's confirmation — that does not mean the work was accepted.
- Archiving moves files and keeps them; removing from the list keeps the file on disk. Before deleting, check the real path, the authorization scope and how to recover. Do not treat "clear sidebar" as deleting files.

## Read-only queries

`guide` is a built-in command. First get `task_entries` with `tasks`, then pass each `task_id` verbatim to `status --workspace <same absolute dir> --task-id <ID>`. Scripts use `-TaskId`. The old `--task` still works. IDs are derived from the path — after a rename or move, list again; a recreated same-named directory may reuse the ID. Do not pair rows by array index.

`handoff_candidate` is true only when the ledger shows 「已完成」 (completed). 「执行中」 (active) is not eligible for hand-off. A candidate does not prove delivery or acceptance.

`task_not_found` → list tasks again. `ledger_missing` → the task was recognized but has no ledger. `access_denied` / `read_failed` → access restricted or read failed. On failure the count is unknown — do not report it as zero.

## Protocol cheat-sheet (write these literally)

| Thing | Value |
|---|---|
| workspace index | `index.md` |
| task files | `readme.md`, `ledger.md` |
| tickets in | `agents\<code>\inbox\` then `agents\<code>\inbox\在做\` |
| receipts out | `agents\<code>\outbox\` |
| deliverables | `产出\<number>\` |
| archive | `_归档\` |
| ticket header | `派: <who>` |
| where-field | `东西在哪：<absolute path>` (or a `## 东西在哪` section) |
| ticket file name | `YF-YYYYMMDD-NNN.md` |
