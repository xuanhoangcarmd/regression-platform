# Feature Specification: Remote Execution Agent

**Feature Directory**: `specs/012-remote-execution-agent`
**Created**: 2026-11-30
**Status**: Draft

> Focus on **WHAT** and **WHY**, not HOW. Written for stakeholders, not implementers.

---

## Summary

Some target environments (Staging, LIVE/PROD) block the platform server's network address but
accept calls from company machines. Every run can now be executed either by the server (Start on
the web, as today) or by an **Execution Agent**: a small desktop app a QC member runs on any
company Windows machine. Whoever starts the run executes it. The platform still owns the run — it
prepares exactly what to call, stores the results, shows status and blocks conflicting actions —
while the agent only makes the calls from an allowed machine.

---

## User Scenarios & Testing *(mandatory)*

### Primary User Flow

1. A QC member creates a run (e.g. AAP · STG) on the web. It is **Pending**.
2. On a company machine, the QC member opens the Execution Agent (one file, no installation),
   enters the server address and their agent token once, then enters the **Run ID** (or picks it
   from the agent's run list) and presses **Run**. The agent starts the run itself — no Start on
   the web is needed. (Pressing **Start** on the web instead runs it on the server, as today.)
3. The run list in the agent shows Pending / Queued runs (to run) and recent Failed / Cancelled runs
   (to **Continue** — only the requests without a response are executed).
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
| 1 | A Pending run | the agent presses Run | the agent starts and executes it; the server does not call any API for it |
| 2 | A Pending run | a user presses Start on the web | it runs on the server exactly as today |
| 3 | A run waiting in the server queue (Queued) | the agent takes it | the agent executes it; the server skips it when its turn comes |
| 3b | A run taken by the agent | the web list / detail is open | it shows **Running · <agent>@<machine>**; Edit / Start / Re-run / Delete are blocked |
| 4 | An agent is executing a run | the user presses **Stop** on the web | the run becomes Cancelled and the agent stops within one heartbeat (≤ 30 s) |
| 5 | An agent is executing a run | the agent machine sleeps / loses network for over 2 minutes | the run is marked Failed; responses stored so far are kept; **Continue** (web → server, or agent) executes only the missing requests |
| 6 | The agent sent a batch but did not get the acknowledgement | it sends the same batch again | no duplicate responses are stored |
| 7 | A Running or Completed run | the agent tries to take it | it is refused with a clear reason (Completed → use Re-run All on the web) |
| 8 | The agent's version is older than the minimum the server requires | the user presses Run | the agent refuses and tells the user to download the new version |
| 9 | A request with a missing or wrong agent token | any agent action | refused (unauthorized); nothing changes |
| 10 | A PROD (LIVE) run | the user presses Run in the agent | the agent asks for an explicit confirmation showing the environment and request count before calling anything |
| 11 | A run being executed by an agent | the web run list / detail is open | progress (executed / total, %) updates from the stored responses |

### Edge Cases

- **Two agents** try the same run: only the first claim wins; the second is refused.
- **Server worker and agent**: a run is executed by exactly one of them — whoever moves it to
  Running first; the other is refused / skips it.
- **Blocked environment started on the web by mistake**: the server executes it and every call
  fails with a connection error; stop it and Continue / Re-run it from the agent.
- **Large runs** (thousands of requests): the agent receives the plan without timeouts and sends
  responses in bounded batches; progress keeps moving.
- **Very large response bodies**: stored the same way as server-executed responses.
- **Agent closed mid-run**: same as a lost connection (scenario 5).
- **Re-run All / Continue on the web** always use the server; **Continue in the agent** uses the agent.
- **Continue of a run used in a compare** is refused (as on the web).
- **Secrets**: header values marked secret in Configurations reach the agent only inside the plan,
  are used for the calls and are never written to the agent machine's disk or logs.

---

## Functional Requirements *(mandatory)*

**Who executes a run**

- **FR-1**: Every run, in every environment, MUST be executable by the server (Start / Re-run All /
  Continue on the web, as today) or by an Execution Agent; there is no per-environment setting.
- **FR-2**: The agent MUST be able to take a Pending run (start it), a Queued run (before the server
  worker reaches it) and a Failed / Cancelled run (continue it).
- **FR-3**: A run MUST be executed by only one executor: whoever moves it to Running first owns it;
  the other is refused (agent) or skips it (server worker).

**Agent access**

- **FR-4**: Every agent action MUST require a valid agent token; tokens are configured on the
  server, each with a display name (person or machine). Invalid / missing tokens are refused.
- **FR-5**: The server MUST publish the minimum agent version; the agent MUST refuse to execute when
  it is older.
- **FR-6**: The agent MUST be able to list the runs it can take: Pending / Queued, plus Failed /
  Cancelled of the last 14 days (id, status, project, title, sprint, environment, responses already
  stored).

**Execution**

- **FR-7**: Taking a run MUST atomically move it to Running, record which agent (name + machine)
  owns it, and refuse when the run is Running or Completed. Continuing keeps its stored responses.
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

- **FR-14**: The run list and detail MUST show **Running · <agent name>@<machine>** for
  agent-executed runs, and their progress (executed / total).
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
| Run | `Run` | `ExecutorInstance` holds the owning agent (name + machine); `HeartbeatAt` reused; `TotalRequest` set to the planned total for progress. No schema change |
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
- **SC-5**: No run is ever executed by the server and an agent at the same time.
- **SC-6**: The agent starts on a clean company Windows machine by copying one file.

---

## Scope

**In scope**: agent token auth + minimum version; available-runs list, claim (start / take /
continue), plan, response batches, heartbeat, finish; web state and progress; the desktop agent app
(step 2).

**Out of scope**: automatic agent pickup without a user (tray / service mode); agents for non-Windows
machines; per-user web login / permissions (the platform has no user accounts yet); auto-update of
the agent; compare / report execution on agents.

---

## Assumptions

- "LIVE" is the existing **PROD** environment value.
- Agent tokens are a short server-side list (name + token) set by the admin in server configuration;
  no token management UI in this feature.
- No per-environment execution setting (an earlier draft had one): who executes a run is decided by
  who starts it. STG / LIVE runs should be started from the agent.
- The plan is built when the agent asks for it (after claim), so Continue / Re-run naturally skip or
  include the right requests.
- Heartbeat interval / stale threshold reuse the current server executor values (20 s / 2 min).
- Delivery in two steps: **step 1** server + web (FR-1..FR-15), **step 2** the agent app (FR-16..FR-19).
