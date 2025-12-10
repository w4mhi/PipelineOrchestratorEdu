# Tasks: Intelligent Pipeline Orchestrator

**Input**: Design documents from `/specs/001-pipeline-orchestrator/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/

**Tests**: Phase 9 includes comprehensive testing per Constitution Article IX (minimum 70% code coverage for orchestration services).

**Organization**: Tasks are grouped by user story to enable independent implementation and testing of each story.

## Format: `[ID] [P?] [Story?] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1, US2, US3, US4, US5)
- Include exact file paths in descriptions

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Project initialization and basic structure

- [X] T001 Create .NET 9 solution with PipelineOrchestrator project using `dotnet new web -n PipelineOrchestrator`
- [X] T002 Create test project PipelineOrchestrator.Tests using `dotnet new xunit`
- [X] T003 Create Directory.Packages.props for central package management with Microsoft.AspNetCore.App (9.0), xUnit (2.6), Moq (4.20), FluentAssertions (6.12)
- [X] T004 Create global.json specifying .NET 9.0 SDK version
- [X] T005 [P] Create project folder structure: Models/, Services/, Workers/, Hubs/, Components/, wwwroot/
- [X] T006 [P] Create test folder structure: Unit/, Integration/, Concurrency/
- [X] T007 [P] Create README.md with architecture overview and setup instructions per quickstart.md
- [X] T008 [P] Create .gitignore for .NET projects (bin/, obj/, *.user, etc.)

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core infrastructure that MUST be complete before ANY user story can be implemented

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

### Configuration & Models

- [X] T009 Create appsettings.json with Pipeline configuration section (worker counts, intervals, thresholds) per research.md
- [X] T010 Create appsettings.Development.json with development-specific overrides
- [X] T011 [P] Create PipelineConfig.cs model in PipelineOrchestrator/Models/ with IOptions<T> pattern
- [X] T012 [P] Create TaskPriority enum in PipelineOrchestrator/Models/TaskPriority.cs (High, Medium, Low)
- [X] T013 [P] Create WorkerCapability enum in PipelineOrchestrator/Models/WorkerCapability.cs (Fast, Medium, Slow, NotApplicable)
- [X] T014 [P] Create HealthState enum in PipelineOrchestrator/Models/HealthState.cs (Healthy, Degraded, Unhealthy)
- [X] T015 [P] Create StageId enum in PipelineOrchestrator/Models/StageId.cs (Stage1_Generator, Stage2_Processor, Stage3_Aggregator)

### Core Entity Models

- [X] T016 [P] Create PipelineTask.cs in PipelineOrchestrator/Models/ with TaskId, Priority, ComputationalRange, Status, timestamps
- [X] T017 [P] Create HealthStatus.cs in PipelineOrchestrator/Models/ with State, ResponseTimeMs, ConsecutiveFailures, CircuitBreakerState
- [X] T018 [P] Create WorkerInfo.cs in PipelineOrchestrator/Models/ with WorkerId, StageId, CapabilityLevel, HealthStatus, CurrentTask, metrics
- [X] T019 [P] Create PipelineStage.cs in PipelineOrchestrator/Models/ with StageId, Name, WorkerCount, queue depths, throughput
- [X] T020 [P] Create PipelineEvent.cs in PipelineOrchestrator/Models/ with EventId, Timestamp, EventType, WorkerId, TaskId, Description, Metadata
- [X] T021 [P] Create QueueMetrics.cs in PipelineOrchestrator/Models/ with QueueId, CurrentDepth, MaxDepth, EnqueueCount, DequeueCount

### DTOs for SignalR

- [X] T022 [P] Create PipelineStateSnapshot.cs in PipelineOrchestrator/Models/ with Timestamp, Stages, TotalThroughput, HealthyWorkers, RecentEvents
- [X] T023 [P] Create PipelineStageSnapshot.cs in PipelineOrchestrator/Models/ nested in snapshot with stage data
- [X] T024 [P] Create WorkerSnapshot.cs in PipelineOrchestrator/Models/ nested in snapshot with worker data
- [X] T025 [P] Create ThroughputDataPoint.cs in PipelineOrchestrator/Models/ with Timestamp and TasksCompleted

### Core Services (Interfaces)

- [X] T026 [P] Create IPipelineOrchestrator.cs interface in PipelineOrchestrator/Services/ with RegisterWorker, GetStage2QueueDepth methods
- [X] T027 [P] Create ITaskScheduler.cs interface in PipelineOrchestrator/Services/ with SelectWorkerForTask, AssignTask methods
- [X] T028 [P] Create IHealthMonitor.cs interface in PipelineOrchestrator/Services/ with TrackWorkerHealth, GetWorkerHealth methods
- [X] T029 [P] Create IMetricsCollector.cs interface in PipelineOrchestrator/Services/ with CollectMetrics, GetPipelineState methods

### Infrastructure Setup

- [X] T030 Configure Program.cs with Blazor Server, SignalR, and hosted services registration
- [X] T031 Add CORS configuration in Program.cs for localhost development
- [X] T032 Configure structured logging with ILogger<T> in Program.cs
- [X] T033 Add Scalar.AspNetCore package and configure MapScalarApiReference for REST API documentation in Program.cs

**Checkpoint**: Foundation ready - user story implementation can now begin in parallel

---

## Phase 3: User Story 1 - Monitor Real-Time Pipeline Health and Throughput (Priority: P1) 🎯 MVP

**Goal**: Display three pipeline stages with worker health indicators, queue depths, and real-time throughput metrics updating every 2 seconds via SignalR

**Independent Test**: Launch dashboard with running pipeline and verify all three stages display with health indicators (🟢🟡🔴), queue depths, and throughput updating every 2 seconds without page refresh

### Core Pipeline Services

- [X] T034 [US1] Implement PipelineOrchestratorService.cs in PipelineOrchestrator/Services/ with worker registration, queue management, stage tracking using ConcurrentDictionary
- [X] T035 [US1] Implement MetricsCollectorService.cs in PipelineOrchestrator/Services/ with CollectCurrentState, CalculateThroughput, GetQueueDepths methods
- [X] T036 [US1] Implement HealthMonitorService.cs as BackgroundService in PipelineOrchestrator/Services/ polling workers every 5s with jitter, updating health status

### Basic Workers (Stage 1, 3)

- [X] T037 [P] [US1] Implement GeneratorWorker.cs as BackgroundService in PipelineOrchestrator/Workers/ generating prime-number tasks at 3-5 per 10s
- [X] T038 [P] [US1] Implement AggregatorWorker.cs as BackgroundService in PipelineOrchestrator/Workers/ collecting results from Stage 3 input queue
- [X] T039 [US1] Add worker registration logic in GeneratorWorker and AggregatorWorker to register with orchestrator on startup

### Stage 2 Processor Workers (Basic Implementation)

- [X] T040 [US1] Implement ProcessorWorker.cs as BackgroundService in PipelineOrchestrator/Workers/ with capability level (Fast/Medium/Slow), prime calculation logic
- [X] T041 [US1] Add configurable processing speeds based on WorkerCapability in ProcessorWorker (Fast: 2-3s, Medium: 4-6s, Slow: 7-10s)
- [X] T042 [US1] Implement random failure simulation (10% probability) in ProcessorWorker with health state transitions
- [X] T042.1 [US1] Implement task failure handling in ProcessorWorker (mark task as Failed, log failure reason, re-enqueue to Stage 2 input queue)
- [X] T042.2 [US1] Add dead letter collection to PipelineOrchestratorService for tasks that fail 3+ times with failure metadata

### SignalR Real-Time Updates

- [X] T043 [US1] Create IPipelineClient.cs interface in PipelineOrchestrator/Hubs/ with ReceivePipelineState method
- [X] T044 [US1] Implement PipelineHub.cs in PipelineOrchestrator/Hubs/ inheriting Hub<IPipelineClient> with GetCurrentState method
- [X] T045 [US1] Implement BroadcastService.cs as BackgroundService in PipelineOrchestrator/Services/ broadcasting state every 2s via IHubContext

### Blazor Dashboard Components

- [X] T046 [US1] Create Dashboard.razor in PipelineOrchestrator/Components/Pages/ with SignalR connection setup and state management
- [X] T047 [US1] Create PipelineVisualization.razor in PipelineOrchestrator/Components/ displaying three stages as connected boxes with flow arrows
- [X] T048 [US1] Add worker health indicator grid to PipelineVisualization showing 🟢🟡🔴 status per worker
- [X] T049 [US1] Add queue depth displays to each stage box in PipelineVisualization (input/output queue counts)
- [X] T050 [US1] Add stage throughput display (tasks per minute) to each stage box
- [X] T051 [US1] Create PerformanceChart.razor in PipelineOrchestrator/Components/ rendering live line chart for last 60 seconds throughput
- [X] T052 [US1] Implement SignalR client JavaScript in wwwroot/js/signalr-client.js with automatic reconnection
- [X] T053 [US1] Add CSS styling in wwwroot/css/app.css for pipeline visualization, health indicators, and chart styling

### Integration

- [X] T054 [US1] Wire up all services and workers in Program.cs with DI registration (AddHostedService for workers, AddSingleton for services)
- [X] T055 [US1] Configure SignalR hub routing in Program.cs (MapHub<PipelineHub>("/pipelineHub"))
- [X] T056 [US1] Add bottleneck detection logic to MetricsCollectorService (identify stage with highest queue depth)

### Graceful Shutdown & Queue Synchronization

- [X] T056.1 [US1] Implement graceful shutdown in PipelineOrchestratorService with stage-by-stage channel closure (Stage 1 → Stage 2 → Stage 3)
- [X] T056.2 [US1] Add queue depth synchronization logic to sync counters with actual channel.Reader.Count during shutdown
- [X] T056.3 [US1] Add worker health status updates in all worker exit paths (ChannelClosedException, OperationCanceledException)
- [X] T056.4 [US1] Update HealthMonitorService to skip health checks when pipeline state is ShuttingDown or Stopped
- [X] T056.5 [US1] Add throughput clearing logic to MetricsCollectorService when state changes to ShuttingDown/Stopped
- [X] T056.6 [US1] Update worker heartbeat timestamps during shutdown health reset to prevent false unhealthy marks

### Enhanced Bottleneck Visualization

- [X] T056.7 [US1] Add Stage 1 bottleneck detection in Dashboard.razor checking output queue >= 60% (Warning) and >= 90% (Critical)
- [X] T056.8 [US1] Add Stage 2 bottleneck detection checking both input AND output queues, displaying worse pressure
- [X] T056.9 [US1] Add Stage 3 bottleneck detection checking input queue >= 60% (Warning) and >= 90% (Critical)
- [X] T056.10 [US1] Update GetQueuePressureClass method to align with bottleneck thresholds: < 60% green, 60-89% yellow, >= 90% red
- [X] T056.11 [US1] Add CSS styling for bottleneck indicators with unified color scheme: yellow gradient for Warning, red gradient with pulse for Critical

**Checkpoint**: At this point, User Story 1 should be fully functional - Dashboard displays pipeline with health, queues, throughput updating in real-time, graceful shutdown working with accurate queue depths, and comprehensive bottleneck visualization across all stages

---

## Phase 4: User Story 2 - Observe Intelligent Task Routing and Priority Handling (Priority: P1)

**Goal**: Show high-priority tasks routing to fastest healthy workers with load balancing decisions visible in recent events panel

**Independent Test**: Inject high-priority task via API and observe: (1) task color-coded in queue, (2) routes to fastest healthy worker, (3) recent events logs the routing decision

### Priority-Based Scheduling

- [ ] T057 [US2] Implement TaskSchedulerService.cs in PipelineOrchestrator/Services/ with SelectWorkerForTask method using priority + capability algorithm
- [ ] T058 [US2] Add priority-based worker selection logic in TaskSchedulerService: High→Fast workers, Medium/Low→round-robin
- [ ] T059 [US2] Add fallback logic for high-priority tasks when fast workers busy (Fast→Medium→Slow cascade)
- [ ] T060 [US2] Add health-aware routing logic in TaskSchedulerService (skip unhealthy workers)
- [ ] T061 [US2] Add idle worker prioritization logic in TaskSchedulerService (prefer idle over busy)

### Event Logging

- [ ] T062 [P] [US2] Implement EventLog service in PipelineOrchestrator/Services/ using ConcurrentQueue with max 30 events (sliding window)
- [ ] T063 [US2] Add event generation in TaskSchedulerService for task assignments with routing reason in metadata
- [ ] T064 [US2] Add event generation in workers for task completions with duration and success status

### Dashboard Components for US2

- [ ] T065 [US2] Create QueueVisualization.razor in PipelineOrchestrator/Components/ displaying Stage 2 input queue with pending tasks
- [ ] T066 [US2] Add color-coding to QueueVisualization (red=High, yellow=Medium, blue=Low priority tasks)
- [ ] T067 [US2] Add task count by priority level to QueueVisualization
- [ ] T068 [US2] Create RecentEventsPanel.razor in PipelineOrchestrator/Components/ displaying last 20-30 events in reverse chronological order
- [ ] T069 [US2] Add auto-scroll to RecentEventsPanel to show newest events
- [ ] T070 [US2] Add event filtering/formatting in RecentEventsPanel for worker health changes, task completions, routing decisions

### Backpressure Mechanism

- [ ] T071 [US2] Add queue depth monitoring to PipelineOrchestratorService (track Stage 2 input queue depth)
- [ ] T072 [US2] Implement backpressure logic in GeneratorWorker (slow down when queue > 20, resume when queue < 15)
- [ ] T073 [US2] Add backpressure indicator to PipelineStateSnapshot and dashboard display

### REST API for Manual Task Injection

- [ ] T074 [P] [US2] Create CreateTaskRequest DTO in PipelineOrchestrator/Models/ with Priority and ComputationalRange
- [ ] T075 [P] [US2] Create TaskResponse DTO in PipelineOrchestrator/Models/ with TaskId, Priority, Status, CreatedAt
- [ ] T076 [US2] Implement TaskController.cs in PipelineOrchestrator/Controllers/ with POST /api/tasks endpoint
- [ ] T077 [US2] Add validation logic to TaskController (range validation, priority validation)
- [ ] T078 [US2] Add backpressure rejection logic to TaskController (503 when queue > 20)

### Integration for US2

- [ ] T079 [US2] Integrate TaskSchedulerService with PipelineOrchestratorService for automatic task routing from Stage 2 queue
- [ ] T080 [US2] Update BroadcastService to include recent events and queue visualization data in snapshot
- [ ] T081 [US2] Add task injection to Dashboard UI (optional button to trigger API call for demo purposes)

**Checkpoint**: At this point, User Stories 1 AND 2 work independently - Dashboard shows intelligent routing with priority handling and event logging

---

## Phase 5: User Story 3 - Track Worker Recovery and Load Rebalancing (Priority: P2)

**Goal**: Show workers transitioning through health states (unhealthy→degraded→healthy) with automatic recovery and load rebalancing

**Independent Test**: Force worker unhealthy, wait 15-20s, verify dashboard shows health transition and orchestrator resumes task assignments with rebalanced load distribution

### Circuit Breaker & Recovery Logic

- [ ] T082 [US3] Add circuit breaker state machine to HealthMonitorService (Closed→Open→HalfOpen transitions)
- [ ] T083 [US3] Implement automatic recovery timer in HealthMonitorService (start 15-20s timer when worker enters unhealthy)
- [ ] T084 [US3] Add degraded state handling in HealthMonitorService (HalfOpen = degraded, test with probe task)
- [ ] T085 [US3] Implement recovery sequence in HealthMonitorService: unhealthy→degraded (after timeout)→healthy (after successful probe)

### Load Rebalancing

- [ ] T086 [US3] Add load rebalancing logic to TaskSchedulerService when worker pool changes (worker recovers or fails)
- [ ] T087 [US3] Implement round-robin distribution algorithm in TaskSchedulerService for Medium/Low priority tasks
- [ ] T088 [US3] Add load variance tracking to MetricsCollectorService (calculate distribution across workers)

### Dashboard Enhancements for US3

- [ ] T089 [US3] Add health state transition events to EventLog (log old state→new state with timestamp)
- [ ] T090 [US3] Update RecentEventsPanel to highlight worker recovery events
- [ ] T091 [US3] Add load distribution visualization to MetricsDashboard showing task distribution across workers

**Checkpoint**: At this point, User Stories 1, 2, AND 3 work independently - System demonstrates resilience with automatic recovery and rebalancing

---

## Phase 6: User Story 4 - Analyze Performance Metrics by Priority Level (Priority: P2)

**Goal**: Display average task completion times segmented by priority level (High/Medium/Low) with comparison showing high-priority tasks complete faster

**Independent Test**: Let pipeline process 20+ tasks per priority, verify metrics dashboard shows average completion times with High < Medium < Low

### Metrics Collection by Priority

- [ ] T092 [US4] Add priority-segmented metrics tracking to MetricsCollectorService (track completion times per priority level)
- [ ] T093 [US4] Implement rolling average calculation for task completion times in MetricsCollectorService
- [ ] T094 [US4] Add P95 latency calculation for each priority level in MetricsCollectorService

### Dashboard Components for US4

- [ ] T095 [US4] Create MetricsDashboard.razor in PipelineOrchestrator/Components/ displaying end-to-end throughput and segmented completion times
- [ ] T096 [US4] Add average completion time display per priority (High/Medium/Low) to MetricsDashboard
- [ ] T097 [US4] Add performance comparison visualization showing High priority completion % faster than Low
- [ ] T098 [US4] Add healthy vs unhealthy worker count display to MetricsDashboard
- [ ] T099 [US4] Add bottleneck stage indicator to MetricsDashboard (highlight stage with highest queue depth)

### Integration for US4

- [ ] T100 [US4] Update PipelineStateSnapshot to include priority-segmented metrics
- [ ] T101 [US4] Update BroadcastService to collect and broadcast priority-level performance data

**Checkpoint**: At this point, User Stories 1-4 work independently - Dashboard provides performance analysis and validation of priority-based routing

---

## Phase 7: User Story 5 - Monitor Individual Worker Details and Current Tasks (Priority: P3)

**Goal**: Display detailed worker metrics including current task details (if busy), health metrics, and performance statistics

**Independent Test**: Click on any Stage 2 worker and verify detail card shows: worker ID, status, current task (if busy) with priority and elapsed time, health metrics (response time, tasks completed, error rate)

### Worker Detail Data Collection

- [ ] T102 [US5] Add current task tracking to WorkerInfo (CurrentTask, AssignedAt timestamp for elapsed time calculation)
- [ ] T103 [US5] Add detailed metrics tracking to WorkerInfo (AverageResponseTime, TasksCompleted, ErrorRate)
- [ ] T104 [US5] Implement metrics update logic in workers (update TasksCompleted, ErrorRate on task completion)

### Dashboard Component for US5

- [ ] T105 [US5] Create WorkerDetailCard.razor in PipelineOrchestrator/Components/ as modal or expandable panel
- [ ] T106 [US5] Add worker ID and current status display (idle/busy/failed) to WorkerDetailCard
- [ ] T107 [US5] Add current task details display to WorkerDetailCard (TaskId, Priority, elapsed time) when worker is busy
- [ ] T108 [US5] Add health metrics display to WorkerDetailCard (average response time, tasks completed count, error rate percentage)
- [ ] T109 [US5] Add real-time elapsed time counter to WorkerDetailCard for current task (updates every second)

### Integration for US5

- [ ] T110 [US5] Update WorkerSnapshot in PipelineStateSnapshot to include detailed worker metrics
- [ ] T111 [US5] Add click handler to worker grid in PipelineVisualization to open WorkerDetailCard
- [ ] T112 [US5] Ensure WorkerDetailCard updates in real-time via SignalR broadcasts

**Checkpoint**: All user stories (1-5) are now independently functional - Dashboard provides comprehensive monitoring from pipeline overview to individual worker details

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Improvements that affect multiple user stories and production readiness

### Observability

- [ ] T113 [P] Add structured logging throughout all services with correlationId, workerId, stage, action, outcome, latencyMs
- [ ] T114 [P] Add comprehensive logging to TaskSchedulerService for all routing decisions
- [ ] T115 [P] Add health check endpoint GET /api/health in TaskController showing system status

### Error Handling

- [ ] T116 [P] Add global exception handling middleware in Program.cs
- [ ] T117 [P] Add try-catch blocks in all worker ExecuteAsync methods with graceful degradation
- [ ] T118 [P] Add error logging for SignalR connection failures with automatic reconnection

### Configuration Validation

- [ ] T119 Implement configuration validation in Program.cs (ensure Stage2FastWorkerCount + Medium + Slow = Stage2WorkerCount)
- [ ] T120 Add startup validation for required configuration values with clear error messages

### Performance Optimization

- [ ] T121 [P] Optimize SignalR broadcast by batching updates (ensure < 200ms broadcast latency)
- [ ] T122 [P] Optimize concurrent queue operations (ensure thread-safe enqueue/dequeue)
- [ ] T123 [P] Add memory limits for event history (ensure max 30 events maintained)

### Documentation

- [ ] T124 [P] Complete README.md with architecture diagram, setup instructions, and troubleshooting guide
- [ ] T125 [P] Add XML documentation comments to all public service interfaces and methods
- [ ] T126 [P] Create demo script document with talking points for live demonstration

### Final Validation

- [ ] T127 Run full pipeline for 10 minutes and verify all success criteria from spec.md
- [ ] T128 Validate quickstart.md instructions work on fresh environment
- [ ] T129 Test dashboard accessibility and browser compatibility (Chrome, Edge, Firefox, Safari)
- [ ] T130 Run stress test with 50 concurrent task submissions via API to verify thread safety

---

## Phase 9: Testing & Quality Assurance

**Purpose**: Validate orchestration logic and ensure system reliability per Constitution Article IX

### Unit Tests (70% coverage target for services)

- [ ] T131 [P] Create TaskSchedulerServiceTests.cs in PipelineOrchestrator.Tests/Unit/ testing SelectWorkerForTask with all priority levels (High/Medium/Low)
- [ ] T132 [P] Create HealthMonitorServiceTests.cs in PipelineOrchestrator.Tests/Unit/ testing circuit breaker state transitions (Closed→Open→HalfOpen→Closed)
- [ ] T133 [P] Create OrchestratorServiceTests.cs in PipelineOrchestrator.Tests/Unit/ testing worker registration, queue management, and backpressure
- [ ] T134 [P] Create MetricsCollectorServiceTests.cs in PipelineOrchestrator.Tests/Unit/ testing throughput calculations and bottleneck detection
- [ ] T135 [P] Create WorkerTests.cs in PipelineOrchestrator.Tests/Unit/ testing failure simulation (10% probability) and health reporting

### Integration Tests

- [ ] T136 Create EndToEndPipelineTests.cs in PipelineOrchestrator.Tests/Integration/ testing full task flow Stage1→Stage2→Stage3 with priority routing
- [ ] T137 Create SignalRHubTests.cs in PipelineOrchestrator.Tests/Integration/ testing real-time state broadcasts every 2 seconds
- [ ] T138 Create BackpressureTests.cs in PipelineOrchestrator.Tests/Integration/ testing queue threshold behavior (activate at 20, resume at 15)

### Concurrency Tests

- [ ] T139 [P] Create QueueConcurrencyTests.cs in PipelineOrchestrator.Tests/Concurrency/ with 50 concurrent task submissions verifying thread safety
- [ ] T140 [P] Create HealthUpdateConcurrencyTests.cs in PipelineOrchestrator.Tests/Concurrency/ testing simultaneous health updates from multiple workers
- [ ] T141 [P] Create WorkerRecoveryTests.cs in PipelineOrchestrator.Tests/Concurrency/ testing multiple workers recovering simultaneously without race conditions

### Coverage Validation

- [ ] T142 Run code coverage analysis using dotnet test with coverlet and verify ≥70% for Services/ folder
- [ ] T143 Fix any uncovered critical paths identified by coverage report (focus on error handling and edge cases)
- [ ] T144 Add missing test cases for edge cases from spec.md (all workers unhealthy, high-priority with all fast workers busy, etc.)
- [ ] T145 Run all tests in CI pipeline and ensure 100% pass rate before final demo

**Checkpoint**: Testing complete - system meets Constitution Article IX requirements with validated reliability

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies - can start immediately
- **Foundational (Phase 2)**: Depends on Setup completion - BLOCKS all user stories
- **User Story 1 (Phase 3)**: Depends on Foundational - MVP baseline
- **User Story 2 (Phase 4)**: Depends on Foundational, can integrate with US1 but independently testable
- **User Story 3 (Phase 5)**: Depends on Foundational + US2 (needs routing logic), builds on recovery mechanisms
- **User Story 4 (Phase 6)**: Depends on Foundational + US2 (needs priority routing), independently adds metrics
- **User Story 5 (Phase 7)**: Depends on Foundational, adds detail view on top of US1 visualization
- **Polish (Phase 8)**: Depends on desired user stories being complete
- **Testing (Phase 9)**: Depends on implementation phases being complete, validates all orchestration logic

### User Story Dependencies

- **US1 (P1)**: Foundation only - establishes baseline pipeline with health monitoring and real-time dashboard
- **US2 (P1)**: Foundation only - adds intelligent routing, but US1 provides visualization context (can develop in parallel with US1)
- **US3 (P2)**: Needs US2 for routing logic, adds recovery mechanisms on top
- **US4 (P2)**: Needs US2 for priority routing to generate metrics, adds analysis dashboard (can develop in parallel with US3)
- **US5 (P3)**: Needs US1 for worker grid, adds detailed drill-down view (can develop in parallel with US3/US4)

### Critical Path (Sequential MVP)

1. Setup (Phase 1) → Foundational (Phase 2)
2. User Story 1 (Phase 3) → **MVP MILESTONE** - Can demo basic pipeline
3. User Story 2 (Phase 4) → Shows intelligence
4. User Story 3 (Phase 5) → Shows resilience
5. User Story 4 (Phase 6) → Shows validation
6. User Story 5 (Phase 7) → Shows completeness
7. Polish (Phase 8) → Production ready
8. Testing (Phase 9) → Quality assurance

### Parallel Opportunities

**Within Setup (Phase 1)**:
- T005, T006, T007, T008 can all run in parallel (different directories/files)

**Within Foundational (Phase 2)**:
- All model creation tasks (T012-T025) can run in parallel
- All interface creation tasks (T026-T029) can run in parallel

**Across User Stories** (after Foundational complete):
- US1 and US2 can be developed in parallel by different developers
- After US2 complete: US3, US4, US5 can all be developed in parallel

**Within User Story 2**:
- T062, T074, T075 can run in parallel (different files)

**Within User Story 4**:
- T095-T099 can run in parallel (different components)

**Within Polish Phase**:
- T113, T114, T115, T116, T117, T118, T121, T122, T123, T124, T125, T126 can all run in parallel

---

## Parallel Execution Examples

### Example 1: Foundational Phase (All Models)
```bash
# Launch all enum and model creation tasks together:
Task T012: Create TaskPriority enum
Task T013: Create WorkerCapability enum
Task T014: Create HealthState enum
Task T015: Create StageId enum
Task T016: Create PipelineTask.cs
Task T017: Create HealthStatus.cs
Task T018: Create WorkerInfo.cs
Task T019: Create PipelineStage.cs
Task T020: Create PipelineEvent.cs
Task T021: Create QueueMetrics.cs
```

### Example 2: User Story 1 (Workers)
```bash
# Launch basic workers in parallel:
Task T037: Implement GeneratorWorker.cs
Task T038: Implement AggregatorWorker.cs
# Then ProcessorWorker after understanding capability pattern
```

### Example 3: Multiple User Stories (Parallel Teams)
```bash
# After Foundational complete:
Team A: Phase 3 (User Story 1) - Pipeline visualization
Team B: Phase 4 (User Story 2) - Intelligent routing
# Once US2 complete:
Team C: Phase 5 (User Story 3) - Recovery
Team D: Phase 6 (User Story 4) - Metrics
Team E: Phase 7 (User Story 5) - Worker details
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. **Week 1**: Complete Phase 1 (Setup) + Phase 2 (Foundational)
   - Day 1-2: Project setup, configuration, models
   - Day 3-5: Core services and interfaces

2. **Week 2**: Complete Phase 3 (User Story 1)
   - Day 1-2: Orchestrator and workers
   - Day 3-4: SignalR hub and dashboard
   - Day 5: Integration and testing
   - **MILESTONE**: Demo basic pipeline with real-time monitoring

### Incremental Delivery (All Stories)

1. **Week 1**: Foundation (Setup + Foundational)
2. **Week 2**: US1 (MVP) → **Demo 1**
3. **Week 3**: US2 (Intelligent routing) → **Demo 2**
4. **Week 4**: US3 (Recovery) + US4 (Metrics) → **Demo 3**
5. **Week 5**: US5 (Worker details) + Polish → **Final Demo**

### Parallel Team Strategy (Fast Track)

With 3 developers after Foundation complete:

- **Week 1**: Foundation together
- **Week 2**: 
  - Dev A: US1 (visualization)
  - Dev B: US2 (routing)
  - Dev C: Polish setup
- **Week 3**: 
  - Dev A: US3 (recovery)
  - Dev B: US4 (metrics)
  - Dev C: US5 (details)
- **Week 4**: Integration + Polish → **Final Demo**

---

## Task Summary

- **Total Tasks**: 147
- **Phase 1 (Setup)**: 8 tasks
- **Phase 2 (Foundational)**: 25 tasks (BLOCKING)
- **Phase 3 (US1 - P1 MVP)**: 25 tasks (includes failed state handling)
- **Phase 4 (US2 - P1)**: 25 tasks
- **Phase 5 (US3 - P2)**: 10 tasks
- **Phase 6 (US4 - P2)**: 10 tasks
- **Phase 7 (US5 - P3)**: 11 tasks
- **Phase 8 (Polish)**: 18 tasks
- **Phase 9 (Testing)**: 15 tasks

**Parallelizable Tasks**: 52 tasks marked with [P]

**Suggested MVP Scope**: Phase 1 + Phase 2 + Phase 3 (User Story 1) = 58 tasks total

**Estimated MVP Effort**: 1-2 weeks for single developer, 1 week for 2+ developers in parallel

**Full Implementation Scope**: All 147 tasks = 4-5 weeks for single developer, 2-3 weeks for team of 3

---

## Notes

- [P] tasks = different files, no dependencies within phase
- [Story] label maps task to specific user story for traceability
- Each user story builds incrementally - can stop at any checkpoint for demo
- Foundation (Phase 2) is CRITICAL - must complete before any user story work
- Phase 9 (Testing) ensures 70% code coverage per Constitution Article IX
- Commit frequently after completing logical task groups
- Validate at each checkpoint before proceeding to next user story
