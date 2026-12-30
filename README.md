# Pipeline Orchestrator

[![CI](https://github.com/w4mhi/PipelineOrchestratorEdu/actions/workflows/ci.yml/badge.svg)](https://github.com/w4mhi/PipelineOrchestratorEdu/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4)

A small program for learning how a multi-stage processing pipeline behaves under load:
bounded queues, backpressure, worker health, retries and a live dashboard. Tasks are
generated, passed through two stages of workers, and everything that happens on the way
is shown in the browser as it happens.

It is a teaching project, built with .NET 9, Blazor Server, SignalR and
`System.Threading.Channels`. It runs in one process, keeps everything in memory, and
fails on purpose so that there is something to watch.

![The dashboard: three stages with their workers and queues, and a bottleneck warning on the generator's full output queue](docs/images/dashboard.png)

## What you can learn from it

| Topic | What to look at | Where in the code |
|---|---|---|
| Bounded queues | Each stage hands its work to the next through a bounded channel; a full channel makes the writer wait | `Services/PipelineOrchestratorService.cs` (`InitializeQueues`, `WriteToOutputQueueAsync`) |
| Backpressure | Generators outrun the rest of the pipeline, their queue fills, and they are held back | `Workers/GenerateTaskAction.cs` |
| Bottleneck detection | Queue fill levels, coloured at 60% and 90%, with a warning that names the slow stage | `Services/MetricsCollectorService.cs`, `Components/Pages/Dashboard.razor` |
| Worker health | Healthy, degraded and unhealthy workers, from failed tasks and from missed heartbeats | `Workers/ProcessTaskAction.cs`, `Services/HealthMonitorService.cs` |
| Retries and dead letters | A failed task returns to its queue; after three failures it is set aside | `Workers/ProcessTaskAction.cs` (`HandleTaskRetryOrDeadLetterAsync`) |
| Pluggable stages | One worker class runs any stage; the stage's action is chosen in configuration | `Workers/GenericWorker.cs`, `Workers/WorkerFactory.cs`, `Workers/IWorkerAction.cs` |
| Real-time UI | The server pushes a snapshot of the whole pipeline every 2 seconds | `Services/BroadcastService.cs`, `Hubs/PipelineHub.cs` |
| Thread safety | Tests that hammer the queues from many threads | `PipelineOrchestrator.Tests/Concurrency/` |

## How the pipeline works

```
 Stage 1                     Stage 2                      Stage 3
 Generator                   Fibonacci Calculator         Prime Calculator
 2 workers                   2 fast + 3 slow workers      1 fast + 2 slow workers
     │                           ▲        │                    ▲
     ▼                           │        ▼                    │
 output queue ──one task──▶ input queue  output queue ──────▶ input queue
 (holds 5)     per 500 ms   (holds 5)    (holds 20)           (holds 20)

                    every 2 s: snapshot ──SignalR──▶ dashboard
```

1. **Generator.** Two workers each create a task every 100 to 500 ms. A task has a random
   priority, which decides the size of its number range: High is 1 to 10,000, Medium is
   1 to 25,000 and Low is 1 to 50,000.
2. **Fibonacci Calculator.** A worker takes a task and computes the first Fibonacci
   numbers of its range, pausing after each number. Fast workers pause 50 ms, slow
   workers 50 to 200 ms.
3. **Prime Calculator.** A worker finds up to 1,000 primes in the task's range. One task
   in four fails before it starts. Slow workers pause 50 to 200 ms after each prime, so a
   single task can keep one busy for a minute or more; the fast worker does not pause.

Between two stages a transfer loop moves one task at a time from the output queue to the
next input queue, waiting 500 ms before each move. With the default settings that loop is
slower than the generators, which is what makes the first queue fill up.

All of these numbers come from `PipelineOrchestrator/appsettings.json`.

## Quick start

You need the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (9.0.100 or
later) and a browser.

```bash
git clone https://github.com/w4mhi/PipelineOrchestratorEdu.git
cd PipelineOrchestratorEdu
dotnet run --project PipelineOrchestrator
```

The program prints its stages and starts the workers:

```
=== Worker Configuration ===
Total Stages: 3
Stage 1 (Generator): 2 workers (Type: Generator)
Stage 2 (Fibonacci Calculator): 5 workers (Type: Fibonacci)
Stage 3 (Prime Calculator): 3 workers (Type: Prime)
===========================
```

Open **http://localhost:5176**. Within a few seconds the queues start to move.

## Reading the dashboard

- **Top row:** tasks per minute over the last 60 seconds, added up across the stages, and
  the count of healthy and unhealthy workers.
- **Stage boxes:** the stage's workers, its input and output queues (tasks waiting, and
  the capacity), and its own tasks per minute.
- **Queue colour:** green under 60% full, yellow from 60%, red from 90%. From 60% a
  warning below the stages says which stage cannot keep up.
- **Worker circles:** 🎲 generator, ⚡ fast, 🐢 slow. The ring and background show health:
  healthy, degraded or unhealthy. Hover over a circle to see the worker's name.
- **Stop Pipeline** lets the queues drain and then stops the workers. **Restart
  Application**, which replaces it, starts them again.

## Experiments

### 1. Watch backpressure hold the generators back

Start the program and look at Stage 1. Its output queue fills in about a second and turns
red; the generators are now waiting for room. A generator that waits more than 3 seconds
is shown as unhealthy until its task gets through.

Then change one thing in `appsettings.json`, restart, and see where the queue builds up:

- set `Queue.InterStageTransferDelayMs` to `0`;
- raise Stage 1's `OutputQueueCapacity` from `5` to `50`;
- raise `TaskGenerationMinDelayMs` and `TaskGenerationMaxDelayMs` to `2000` and `4000`.

### 2. Failures, retries and health

Watch Stage 3. A task that fails goes back to the stage's input queue and is tried again;
after its third failure it goes to the dead-letter queue. The worker that failed turns
degraded, and unhealthy after three failures in a row. Its next success makes it healthy
again. The console log names each step.

Set `Health.WorkerFailureProbability` to `0` for a pipeline that never fails, or to `0.6`
to see workers spend most of their time unhealthy.

### 3. Missed heartbeats

A worker records a heartbeat when it picks up a task. The health monitor checks every
5 seconds and marks a worker unhealthy when its last heartbeat is more than 15 seconds old
(`Health.HealthCheckTimeoutSeconds`). The slow Stage 3 workers take longer than that on
one task, so they turn red while they are in fact busy, and green when they finish.

This is a false alarm, and a common one in real systems. Raise the timeout, or lower
Stage 3's `SlowWorkerMaxDelayMs`, and it goes away.

### 4. Add a task by hand

```bash
curl -X POST http://localhost:5176/api/task \
  -H "Content-Type: application/json" \
  -d '{"priority": "High", "computationalRange": {"start": 1, "end": 5000}}'
```

The task goes into Stage 2's input queue and the reply describes it. When more than
`Queue.BackpressureThreshold` tasks (3) are already waiting there, the reply is
`503 System under high load` instead: the API refuses work that the pipeline cannot take.

### 5. Stop, drain and reset

```bash
curl -X POST http://localhost:5176/api/pipeline/reset
```

The pipeline stops taking new work, lets the queues drain, stops the workers and starts
them again. The dashboard shows each state as it passes.

## HTTP API

| Method and path | Purpose |
|---|---|
| `GET /` | The dashboard |
| `GET /scalar/v1` | API reference you can try requests from |
| `GET /openapi/v1.json` | The OpenAPI document behind it |
| `GET /api/pipeline/state` | `"Running"`, `"ShuttingDown"` or `"Stopped"` |
| `GET /api/pipeline/ready` | `200` with worker counts when the pipeline runs, `503` when it does not |
| `POST /api/pipeline/reset` | Shut down and start again |
| `POST /api/pipeline/shutdown` | Drain the queues and stop the workers |
| `POST /api/task` | Add a task to Stage 2 |
| `GET /api/task/health` | Stage 2's worker count and queue depth |

The dashboard gets its data from the SignalR hub at `/pipelineHub`, which sends
`ReceivePipelineState` with the full snapshot.

## Configuration

Everything is in `PipelineOrchestrator/appsettings.json`, under `Pipeline`. Restart the
program after a change.

**Per stage** (`Stages`, two to ten of them, numbered from 1; the first must be a generator):

| Setting | Meaning | Default |
|---|---|---|
| `StageName` | Name shown on the dashboard | |
| `ActionName` | What the stage's workers do: `Generator`, `Fibonacci` or `Prime` | |
| `FastWorkerCount`, `SlowWorkerCount` | Workers of each kind | 2 and 0, 2 and 3, 1 and 2 |
| `TaskGenerationMinDelayMs`, `TaskGenerationMaxDelayMs` | Generator: pause between two tasks | 100, 500 |
| `FastWorkerDelayMs` | Fast Fibonacci worker: pause after each number | 50 |
| `SlowWorkerMinDelayMs`, `SlowWorkerMaxDelayMs` | Slow worker: pause after each number or prime | 50, 200 |
| `OutputQueueCapacity` | Size of the stage's output queue and of the next stage's input queue | 5, 20, 20 |

**For the whole pipeline:**

| Setting | Meaning | Default |
|---|---|---|
| `Queue.InterStageTransferDelayMs` | Wait before each task moves to the next stage | 500 |
| `Queue.QueueWriteTimeoutMs` | How long a blocked write may take before the worker's health changes | 3000 |
| `Queue.BackpressureThreshold` | Stage 2 queue depth above which `POST /api/task` answers 503 | 3 |
| `Health.WorkerFailureProbability` | Share of Prime tasks that fail | 0.25 |
| `Health.HealthCheckIntervalMs` | How often the health monitor looks at the workers | 5000 |
| `Health.HealthCheckTimeoutSeconds` | Heartbeat age that makes a worker unhealthy | 15 |
| `Tasks.MaxTaskRetries` | Failures before a task goes to the dead-letter queue | 3 |
| `Tasks.HighPriorityRangeEnd`, `MediumPriorityRangeEnd`, `LowPriorityRangeEnd` | Number range by priority | 10000, 25000, 50000 |
| `Tasks.MaxPrimesCalculated`, `Tasks.MaxPrimesStored` | Primes found per task, and how many are kept in the result | 1000, 100 |
| `Monitoring.SignalRBroadcastIntervalMs` | Time between two dashboard updates | 2000 |
| `Monitoring.ThroughputHistorySeconds` | Window for tasks per minute | 60 |

## Project layout

```
PipelineOrchestrator/
  Program.cs          reads the configuration and creates one hosted worker per configured worker
  Models/             tasks, workers, health, configuration, dashboard snapshots (one class per file)
  Services/           orchestrator (queues, transfer, shutdown), health monitor, metrics, broadcast
  Workers/            GenericWorker and the three actions it can run
  Hubs/               SignalR hub
  Controllers/        the HTTP API
  Components/         the Blazor dashboard
PipelineOrchestrator.Tests/
  Unit/               125 tests
  Integration/        14 tests of tasks flowing through real queues
  Concurrency/        9 tests of the queues under parallel access
specs/                the specification, plan and data model the project was built from
docs/                 screenshot and notes for presenting the demo
```

Two class names are older than what the classes do: `ProcessTaskAction` is the `Prime`
action and `AggregateResultsAction` is the `Fibonacci` action.

## Tests

```bash
dotnet test                                        # all 148, about a minute and a half
dotnet test --filter "FullyQualifiedName~.Unit."   # the fast ones
```

## What it does not do

This is a demonstration. It has no persistence, no authentication, one process, and
workers that are fixed at startup. Beyond that, the code is narrower than the
[specification](specs/spec.md) in a few places that matter if you read it to learn:

- **Queues are first in, first out.** A task's priority changes how much work it is, not
  when it runs. The orchestrator can hold a high-priority task for the fastest idle
  healthy worker and keep tasks away from unhealthy workers (`RequestTaskAsync`), but only
  for `Prime` workers in stage 2. With the default configuration stage 2 runs `Fibonacci`,
  so that code does not run.
- **Health follows results, not time.** A worker recovers when a task succeeds. Nothing
  recovers it after a delay.
- **The circuit-breaker state is a label.** It is recorded next to the health state
  (closed, half-open, open) and nothing acts on it.
- **Backpressure is the bounded queue itself.** There is no threshold with hysteresis that
  slows the generators.
- **Seven settings are read by nothing:** `Queue.BackpressureResumeThreshold`,
  `Queue.TaskDequeueDelayMs`, `Health.HealthCheckJitterPercent`,
  `Health.MaxMissedHeartbeats`, `Health.WorkerRecoveryDelayMs`,
  `Monitoring.MaxCompletedTasksStored` and `General.TaskGenerationIntervalMs`.
- **A queue can show more tasks than it holds** ("6 tasks of 5"), because a write that is
  waiting for room is counted too.

Each of these is a good exercise: the tests make it safe to try.

## Troubleshooting

- **Port 5176 is in use.** Run on another one:
  `dotnet run --project PipelineOrchestrator -- --urls http://localhost:5200`.
  Setting `ASPNETCORE_URLS` has no effect, because `appsettings.json` names the address.
- **Many workers are red.** That is the demonstration. See experiments 2 and 3.
- **Nothing moves after "Stop Pipeline".** That is the stopped state; press
  **Restart Application** or call `POST /api/pipeline/reset`.

## More documents

| Document | Content |
|---|---|
| [specs/spec.md](specs/spec.md) | What the project set out to do |
| [specs/plan.md](specs/plan.md), [specs/research.md](specs/research.md) | Design decisions and the options considered |
| [specs/data-model.md](specs/data-model.md) | Entities and their relations |
| [specs/contracts/api-contracts.md](specs/contracts/api-contracts.md) | HTTP and SignalR contracts |
| [specs/implementation.md](specs/implementation.md) | Implementation notes |
| [specs/constitution.md](specs/constitution.md) | The coding rules the code follows (explicit types, one class per file, and so on) |
| [docs/demo-guide.md](docs/demo-guide.md) | Checklist and talking points for presenting it |

## Further reading

- [System.Threading.Channels](https://learn.microsoft.com/dotnet/core/extensions/channels)
- [Circuit Breaker pattern](https://learn.microsoft.com/azure/architecture/patterns/circuit-breaker) and [Retry pattern](https://learn.microsoft.com/azure/architecture/patterns/retry)
- [SignalR](https://learn.microsoft.com/aspnet/core/signalr/introduction) and [Blazor](https://learn.microsoft.com/aspnet/core/blazor/)
- [Back-pressure in the Reactive Manifesto glossary](https://www.reactivemanifesto.org/glossary#Back-Pressure)

## License

[MIT](LICENSE)
