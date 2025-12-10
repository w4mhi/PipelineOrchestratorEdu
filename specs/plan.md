# Implementation Plan: Intelligent Pipeline Orchestrator

**Branch**: `001-pipeline-orchestrator` | **Date**: December 9, 2025 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/001-pipeline-orchestrator/spec.md`

**Note**: This template is filled in by the `/speckit.plan` command. See `.specify/templates/commands/plan.md` for the execution workflow.

## Summary

Build a three-stage data processing pipeline with 8 workers (2 generators, 4 processors with varying speeds, 2 aggregators) demonstrating health monitoring, priority-based task scheduling (High/Medium/Low), and automatic load balancing. The system features a real-time Blazor Server dashboard with SignalR updates every 2 seconds, showing pipeline visualization, worker health indicators (🟢🟡🔴), queue depths, throughput metrics, and recent events. Workers simulate failures (10% probability) and auto-recover after 15-20 seconds. High-priority tasks route to fastest available healthy workers. Backpressure activates when Stage 2 queue exceeds 20 tasks. All data stored in-memory using thread-safe collections. Designed as a single-process demonstration system running on .NET 9.

## Technical Context

**Language/Version**: C# with .NET 9.0 (latest LTS)  
**Primary Dependencies**: ASP.NET Core 9.0, Blazor Server, SignalR, System.Threading.Channels, Scalar.AspNetCore (for API documentation)  
**Storage**: In-memory only (ConcurrentQueue<T>, ConcurrentDictionary<TKey, TValue>, Channel<T>)  
**Testing**: xUnit, Moq, FluentAssertions, Microsoft.AspNetCore.Mvc.Testing  
**Target Platform**: Cross-platform (Windows, macOS, Linux) - requires .NET 9 SDK
**Project Type**: Web application (Blazor Server with backend services)  
**Performance Goals**: 15+ tasks/minute throughput, <500ms task routing latency, 2-second UI update intervals, UI remains responsive at 30+ fps  
**Constraints**: Single process, no external dependencies, <200ms SignalR broadcast latency, dashboard accessible at localhost:5176  
**Scale/Scope**: 8 workers, 3 stages, ~100 concurrent tasks max, 20-30 events in history, 60-second throughput chart, designed for 90-minute live demo

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

The following MUST be explicitly addressed before proceeding:

- **Registry Integration**: ✅ Workers register with orchestrator at startup (WorkerId, StageId, CapabilityLevel, HeartbeatInterval=5s, MaxMissedHeartbeats=3)
- **Discovery Read Model**: ✅ Orchestrator filters workers by: HealthStatus (healthy/degraded/unhealthy), CurrentLoad (idle/busy), CapabilityLevel (fast/medium/slow for Stage 2). P95 latency target <500ms for task assignment.
- **Heartbeat Strategy**: ✅ Interval=5s, Jitter=±10% (4.5-5.5s to avoid thundering herd), MaxMissedHeartbeats=3 (worker marked unhealthy after 15s silence)
- **Circuit Breaker Parameters**: ✅ FailureThreshold=3 consecutive errors, OpenDuration=15s, HalfOpenProbeCount=1. Unhealthy workers enter open state (no task assignments).
- **Re-Registration Flow**: ✅ Worker recovery: Query current status → Reset error counters → Transition unhealthy→degraded→healthy over 15-20s → Orchestrator resumes task assignments. Idempotent.
- **Observability**: ✅ Metrics: heartbeat_success_total, heartbeat_miss_total, circuit_breaker_state, task_assignment_decisions, queue_depth_by_stage, throughput_by_stage_per_minute. Logs: correlationId, workerId, stage, action, outcome, latencyMs.
- **ACID Transactions**: ✅ Atomic operations: Worker health status updates (using Interlocked for counters), task queue operations (ConcurrentQueue), event log appends (lock-free append-only list).
- **Namespace Plan**: ✅ PipelineOrchestrator.Models, PipelineOrchestrator.Services, PipelineOrchestrator.Hubs, PipelineOrchestrator.Components (Blazor), PipelineOrchestrator.Workers.
- **Directory.Packages.props**: ✅ Central package management: Microsoft.AspNetCore.App (9.0), Microsoft.Extensions.Hosting (9.0), xUnit (2.6), Moq (4.20), FluentAssertions (6.12).
- **Security**: ✅ Demo uses HTTP (localhost:5176). Production would enforce HTTPS. No authentication required for demo. Rate limiting N/A (single-user demo).
- **Dashboard Requirements**: ✅ Panels: Pipeline visualization (3 stages), Worker health grid (status distribution), Queue depths, Throughput chart (last 60s), Recent events (last 20-30), Metrics summary (P95 latency by priority, bottleneck indicator).
- **Test Matrix**: ✅ Categories: Unit tests (orchestrator logic, scheduling algorithm), Integration tests (end-to-end pipeline flow), Concurrency tests (50 concurrent task submissions), Circuit breaker tests (state transitions), Recovery tests (worker failure→recovery).

**Gate Status**: ✅ PASSED - All items explicitly addressed with concrete values from specification.

## Project Structure

### Documentation (this feature)

```text
specs/[###-feature]/
├── plan.md              # This file (/speckit.plan command output)
├── research.md          # Phase 0 output (/speckit.plan command)
├── data-model.md        # Phase 1 output (/speckit.plan command)
├── quickstart.md        # Phase 1 output (/speckit.plan command)
├── contracts/           # Phase 1 output (/speckit.plan command)
└── tasks.md             # Phase 2 output (/speckit.tasks command - NOT created by /speckit.plan)
```

### Source Code (repository root)
<!--
  ACTION REQUIRED: Replace the placeholder tree below with the concrete layout
  for this feature. Delete unused options and expand the chosen structure with
  real paths (e.g., apps/admin, packages/something). The delivered plan must
  not include Option labels.
-->

```text
PipelineOrchestrator/
├── PipelineOrchestrator.csproj
├── Program.cs
├── appsettings.json
├── appsettings.Development.json
├── Models/
│   ├── PipelineTask.cs
│   ├── WorkerInfo.cs
│   ├── HealthStatus.cs
│   ├── PipelineStage.cs
│   ├── PipelineEvent.cs
│   ├── QueueMetrics.cs
│   └── WorkerCapability.cs
├── Services/
│   ├── IPipelineOrchestrator.cs
│   ├── PipelineOrchestratorService.cs
│   ├── ITaskScheduler.cs
│   ├── TaskSchedulerService.cs
│   ├── IHealthMonitor.cs
│   ├── HealthMonitorService.cs
│   ├── IMetricsCollector.cs
│   └── MetricsCollectorService.cs
├── Workers/
│   ├── GeneratorWorker.cs
│   ├── ProcessorWorker.cs
│   └── AggregatorWorker.cs
├── Hubs/
│   └── PipelineHub.cs
├── Components/
│   ├── Pages/
│   │   └── Dashboard.razor
│   ├── PipelineVisualization.razor
│   ├── WorkerDetailCard.razor
│   ├── QueueVisualization.razor
│   ├── MetricsDashboard.razor
│   ├── RecentEventsPanel.razor
│   ├── PerformanceChart.razor
│   └── _Imports.razor
├── Controllers/
│   └── TaskController.cs
└── wwwroot/
    ├── css/
    │   └── app.css
    └── js/
        └── signalr-client.js

PipelineOrchestrator.Tests/
├── PipelineOrchestrator.Tests.csproj
├── Unit/
│   ├── TaskSchedulerServiceTests.cs
│   ├── HealthMonitorServiceTests.cs
│   ├── OrchestratorServiceTests.cs
│   └── WorkerTests.cs
├── Integration/
│   ├── EndToEndPipelineTests.cs
│   └── SignalRHubTests.cs
└── Concurrency/
    ├── QueueConcurrencyTests.cs
    ├── HealthUpdateConcurrencyTests.cs
    └── WorkerRecoveryTests.cs

Directory.Packages.props
global.json
README.md
```

**Structure Decision**: Selected **Web application structure** (Blazor Server). This is a single ASP.NET Core project containing both backend services (orchestrator, workers, health monitoring) and Blazor frontend (dashboard components). All code resides in the `PipelineOrchestrator/` directory following clean architecture: Models (pure data), Services (business logic with interfaces), Workers (background services), Hubs (SignalR), Components (Blazor UI), Controllers (REST API). Test project mirrors source structure with Unit, Integration, and Concurrency test categories. Central package management via Directory.Packages.props enforces version consistency.

## Complexity Tracking

> **No violations - Constitution Check passed fully**

The implementation aligns with all constitutional principles:

- **Article I (Architectural Simplicity)**: Single .NET process, in-memory storage, no external dependencies
- **Article II (Real-Time Observability)**: SignalR with 2-second updates, immediate visual feedback
- **Article III (Resilience)**: Auto-recovery, simulated failures, health-aware routing
- **Article IV (Intelligent Scheduling)**: Priority-based routing, capability-aware assignment
- **Article V (Code Quality)**: Clear naming, single responsibility, structured folders
- **Article VI (Performance)**: Controlled throughput (3-5 tasks/10s), responsive UI
- **Article VII (Configuration)**: appsettings.json for tunable parameters
- **Article VIII (Error Handling)**: Structured logging, graceful degradation
- **Article IX (Testing)**: xUnit tests covering orchestration logic
- **Article X (Documentation)**: README, architecture diagram, quickstart guide

No complexity justification needed.
