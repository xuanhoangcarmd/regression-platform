# Regression Execution Agent

Desktop app that executes regression runs for environments the platform server cannot reach (STG / LIVE
block the server's IP), from a company machine that is allowed. The platform still owns the run: it
prepares every call, stores the responses, shows progress and blocks conflicting actions. Spec:
`specs/012-remote-execution-agent/spec.md`.

## For QC — how to use

1. Copy `RegressionAgent.exe` anywhere on a company Windows 10/11 (64-bit) machine and run it. Nothing to
   install.
2. **Server URL**: the platform API address (ask the admin, e.g. `https://<server>/regression-platform-api`).
   **Token**: your personal agent token (ask the admin). Press **Connect** — both are remembered for your
   Windows account (the token is encrypted).
3. On the web, create the run — **do not press Start** (Start on the web runs it on the server, which STG /
   LIVE block).
4. In the agent, pick the run in the list (or type its **Run ID**) and press **▶ Run**: the agent starts it.
   The list shows Pending / Queued runs (to run) and Failed / Cancelled runs of the last 14 days (the button
   becomes **▶ Continue**: only the requests without a response run). LIVE (PROD) runs ask for confirmation
   and use at most 2 calls at a time.
5. The web shows **Running · you@machine** with progress. **■ Stop** (agent) or **Stop** (web) halts it;
   responses already executed are kept — **Continue** it later from the agent.

If the machine sleeps or loses network for more than 2 minutes the run becomes *Failed* — **Continue** it.

## For developers — build a release

```powershell
cd src/agent/RegressionPlatform.Agent
dotnet publish -c Release
# -> bin\Release\net9.0-windows\win-x64\publish\RegressionAgent.exe (single self-contained file)
```

- Bump `<Version>` in `RegressionPlatform.Agent.csproj` for every release. When an old agent must no longer
  run, raise `Agent:MinVersion` on the server — older agents are refused with a "download the latest" message.
- Server config (appsettings, not committed): `Agent:Tokens` = `[{ "Name": "qc-name", "Token": "<random>" }]`.
- The agent never writes plans (URLs, headers with secrets, bodies) to disk or logs; only the server URL and
  the DPAPI-encrypted token are saved (`%LOCALAPPDATA%\RegressionAgent\settings.json`).
