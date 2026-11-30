# Feature Specification: Remote Execution Agent

**Feature Directory**: `specs/012-remote-execution-agent`
**Created**: 2026-11-30
**Status**: Draft

> Focus on **WHAT** and **WHY**, not HOW. Written for stakeholders, not implementers.

---

## Summary

Some target environments (Staging, LIVE/PROD) block the platform server's network address but
accept calls from company machines. This feature lets those environments be executed by an
**Execution Agent**: a small desktop app a QC member runs on any company Windows machine. The
platform still owns the run — it prepares exactly what to call, stores the results, shows status
and blocks conflicting actions — while the agent only makes the calls from an allowed machine.

---

## User Scenarios & Testing *(mandatory)*

### Primary User Flow

1. An admin marks an environment of a project (e.g. AAP · STG) as **executed by agent** in
   Configurations.
2. A QC member creates a run for that environment on the web and presses **Start**. The run shows
   **Waiting for agent** instead of being executed by the server.
3. On a company machine, the QC member opens the Execution Agent (one file, no installation),
   enters the server address and their agent token once, then enters the **Run ID** (or picks it
   from the list of runs waiting for an agent) and presses **Run**.
4. The agent asks the platform for the run's prepared requests, calls each one from that machine
   and sends the responses back in batches. The platform stores them exactly like server-executed
   responses.
5. Meanwhile the web shows the run as **Running on <machine name>** with live progress, and blocks
   Edit / Start / Re-run / Delete as for any running run. Stop still works.
6. When every request is done the run becomes **Completed** with the usual totals; compares and
   reports work unchanged.

### Acceptance Scenarios

| # | Given | When | Then |
|---|-------|------|------|
| 1 | AAP · STG is set to agent execution | a user starts a STG run | the run is **Waiting for agent**; the server does not call any API for it |
| 2 | A DEV environment set to server execution | a user starts a DEV run | it runs on the server exactly as today |
| 3 | A run waiting for agent | the agent claims it | the web shows **Running on <machine>**; Edit / Start / Re-run / Delete are blocked |
| 4 | An agent is executing a run | the user presses **Stop** on the web | the run becomes Cancelled and the agent stops within one heartbeat (≤ 30 s) |
| 5 | An agent is executing a run | the agent machine sleeps / loses network for over 2 minutes | the run is marked Failed; responses stored so far are kept; **Continue** re-queues it for an agent and only missing requests are executed |
| 6 | The agent sent a batch but did not get the acknowledgement | it sends the same batch again | no duplicate responses are stored |
| 7 | A run that is not waiting for an agent (e.g. DEV, Pending, Completed) | the agent tries to claim it | it is refused with a clear reason |
| 8 | The agent's version is older than the minimum the server requires | the user presses Run | the agent refuses and tells the user to download the new version |
| 9 | A request with a missing or wrong agent token | any agent action | refused (unauthorized); nothing changes |
| 10 | A PROD (LIVE) run | the user presses Run in the agent | the agent asks for an explicit confirmation showing the environment and request count before calling anything |
| 11 | A run being executed by an agent | the web run list / detail is open | progress (executed / total, %) updates from the stored responses |

### Edge Cases

- **Two agents** try the same run: only the first claim wins; the second is refused.
- **Server worker and agent**: a run of an agent environment is never picked up by the server
  worker, also after a server restart.
- **Configuration changed while waiting**: switching the environment back to server execution
  does not move runs already waiting; they can be stopped and started again.
- **Large runs** (thousands of requests): the agent receives the plan without timeouts and sends
  responses in bounded batches; progress keeps moving.
- **Very large response bodies**: stored the same way as server-executed responses.
- **Agent closed mid-run**: same as a lost connection (scenario 5).
- **Re-run All / Continue** on an agent-environment run: it goes back to **Waiting for agent**.
- **Secrets**: header values marked secret in Configurations reach the agent only inside the plan,
  are used for the calls and are never written to the agent machine's disk or logs.

---

## Functional Requirements *(mandatory)*

**Execution mode**

- **FR-1**: Each project environment configuration MUST have an execution mode: **Server**
  (default, today's behavior) or **Agent**.
- **FR-2**: Users with access to Configurations MUST be able to view and change the execution mode.
- **FR-3**: Starting, re-running or continuing a run whose environment is in Agent mode MUST put it
  in a waiting state (**Waiting for agent**) and MUST NOT be executed by the server worker,
  including after a server restart.

**Agent access**

- **FR-4**: Every agent action MUST require a valid agent token; tokens are configured on the
  server, each with a display name (person or machine). Invalid / missing tokens are refused.
- **FR-5**: The server MUST publish the minimum agent version; the agent MUST refuse to execute when
  it is older.
- **FR-6**: The agent MUST be able to list the runs currently waiting for an agent (id, project,
  title, sprint, environment, request count).

**Execution**

- **FR-7**: Claiming a run MUST atomically move it from waiting to Running, record which agent
  (name + machine) owns it, and refuse when the run is not waiting or already claimed.
- **FR-8**: After claiming, the agent MUST be able to obtain the run's **plan**: for each request
  still without a stored response, the fully prepared call (method, full URL, headers including
  environment headers and the run's language, body), plus the run's parallelism. The agent MUST
  NOT need any project data beyond the plan.
- **FR-9**: The agent MUST be able to send responses in batches (status code, headers, body,
  duration, error). The platform MUST store them through the same storage pipeline as
  server-executed responses (canonical form, hashes, size) and MUST ignore a response for a request
  that already has one (safe retries).
- **FR-10**: The agent MUST send a heartbeat while executing. When the heartbeat reports that the
  run is no longer its own (stopped, re-run, failed as stale), the agent MUST stop calling.
- **FR-11**: The agent MUST be able to finish the run; the platform computes totals and health
  counts from the stored responses (same rules as today).
- **FR-12**: A run whose agent stops heart-beating for over 2 minutes MUST be marked Failed by the
  existing recovery, keeping its stored responses so Continue can finish it.
- **FR-13**: Responses or a finish sent by an agent that no longer owns the run MUST be rejected.

**Web**

- **FR-14**: The run list and detail MUST show **Waiting for agent** and **Running on <agent
  name / machine>** states, and progress (executed / total) for agent-executed runs.
- **FR-15**: All actions blocked for a running run today MUST stay blocked for an agent-executed
  run; Stop MUST remain available.

**Agent app** *(step 2)*

- **FR-16**: The agent MUST be a single file that runs on a standard company Windows machine without
  installing anything else.
- **FR-17**: The agent UI MUST be simple: server address + token (remembered for the Windows user,
  the token stored protected), Run ID input or waiting-runs list, Run / Stop buttons, progress bar,
  pass / fail counts and a short activity log.
- **FR-18**: For PROD runs the agent MUST ask for explicit confirmation and MUST cap concurrent
  calls at a low limit (default 2) regardless of the run's parallelism.
- **FR-19**: The agent MUST NOT write plan contents (URLs with secrets, headers, bodies) to disk or
  logs.

---

## Key Entities *(include if data is involved)*

| Entity | Maps to table | Notes |
|--------|---------------|-------|
| Environment configuration | `ProjectConfiguration` | gains **execution mode** (Server / Agent) |
| Run | `Run` | `Status` gains the waiting-for-agent meaning (Queued + agent mode); `ExecutorInstance` holds the owning agent (name + machine); `HeartbeatAt` reused; total planned requests kept for progress |
| Response | `RunResponse` | unchanged; agent responses stored like server ones |
| Agent token | *(server configuration, not a table)* | name + secret; managed by the server admin |

---

## Success Criteria *(mandatory)*

- **SC-1**: A QC member can execute a STG run of 2,000 requests from a company machine with no
  manual step beyond entering the Run ID and pressing Run.
- **SC-2**: Responses executed by an agent are indistinguishable from server-executed ones in
  compare and report results (same hashes for the same bodies).
- **SC-3**: A Stop pressed on the web halts agent calls within 30 seconds.
- **SC-4**: An interrupted agent run can be finished with Continue without re-executing any request
  that already has a response.
- **SC-5**: Zero runs of agent-mode environments are executed by the server worker.
- **SC-6**: The agent starts on a clean company Windows machine by copying one file.

---

## Scope

**In scope**: execution mode per environment; agent token auth + minimum version; waiting-runs
list, claim, plan, response batches, heartbeat, finish; web states and progress; the desktop agent
app (step 2).

**Out of scope**: automatic agent pickup without a user (tray / service mode); agents for non-Windows
machines; per-user web login / permissions (the platform has no user accounts yet); auto-update of
the agent; compare / report execution on agents.

---

## Assumptions

- "LIVE" is the existing **PROD** environment value.
- Agent tokens are a short server-side list (name + token) set by the admin in server configuration;
  no token management UI in this feature.
- Waiting-for-agent is represented with the existing Queued status plus the environment's mode, so
  existing list filters keep working; the web labels it distinctly.
- The plan is built when the agent asks for it (after claim), so Continue / Re-run naturally skip or
  include the right requests.
- Heartbeat interval / stale threshold reuse the current server executor values (20 s / 2 min).
- Delivery in two steps: **step 1** server + web (FR-1..FR-15), **step 2** the agent app (FR-16..FR-19).
