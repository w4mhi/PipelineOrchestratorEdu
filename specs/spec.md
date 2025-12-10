# Feature Specification: Intelligent Pipeline Orchestrator

**Feature Branch**: `001-pipeline-orchestrator`  
**Created**: December 9, 2025  
**Status**: Draft  
**Input**: User description: "Build an Intelligent Pipeline Orchestrator that manages a multi-stage data processing pipeline with health monitoring, priority-based task scheduling, and automatic load balancing across worker pools."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Monitor Real-Time Pipeline Health and Throughput (Priority: P1)

A DevOps engineer opens the Blazor dashboard and immediately sees the pipeline's three stages visualized with flow arrows, worker health indicators, queue depths, and real-time throughput metrics. They can identify bottlenecks and unhealthy workers at a glance without manual investigation.

**Why this priority**: Core monitoring capability is essential for system observability. Without this, users cannot understand pipeline behavior or diagnose issues. This delivers immediate value as the foundational use case.

**Independent Test**: Can be fully tested by launching the dashboard with a running pipeline and verifying all three stages display with accurate worker counts, health status indicators (🟢🟡🔴), queue depths, and throughput metrics updating every 2 seconds via SignalR.

**Acceptance Scenarios**:

1. **Given** the pipeline is running with all workers healthy, **When** the engineer opens the dashboard, **Then** all three stages display with green health indicators, current queue depths, worker counts, and throughput rates
2. **Given** a Stage 2 worker becomes unhealthy, **When** the dashboard updates, **Then** that worker's indicator changes to red and the stage's healthy worker count decrements
3. **Given** tasks are flowing through the pipeline, **When** viewing the performance chart, **Then** the last 60 seconds of throughput displays as a live-updating graph
4. **Given** Stage 2 queue exceeds 20 tasks, **When** viewing the bottleneck indicator, **Then** Stage 2 is highlighted as the current bottleneck

---

### User Story 2 - Observe Intelligent Task Routing and Priority Handling (Priority: P1)

A DevOps engineer watches as high-priority tasks arrive and observes them being routed to the fastest healthy worker in Stage 2, bypassing the queue. They see the orchestrator's load balancing decisions in the recent events panel and verify that unhealthy workers receive no new tasks.

**Why this priority**: Demonstrates the core intelligence of the system - priority-based scheduling and health-aware routing. This is the primary differentiator and must work for the system to meet its purpose.

**Independent Test**: Can be fully tested by injecting a high-priority task via REST API (or waiting for generator to create one) and observing: (1) task appears in priority queue visualization color-coded, (2) task routes to fastest healthy worker, (3) worker detail card shows the task with priority level and elapsed time, (4) recent events panel logs the routing decision.

**Acceptance Scenarios**:

1. **Given** Stage 2 has 2 fast workers healthy and 1 slow worker healthy, **When** a high-priority task arrives, **Then** the task routes to one of the fast workers and recent events logs "High priority task [ID] assigned to fast worker [ID]"
2. **Given** a fast worker is processing a task and becomes unhealthy, **When** new tasks arrive, **Then** those tasks route to remaining healthy workers and the unhealthy worker receives no new assignments
3. **Given** all fast workers are busy, **When** a high-priority task arrives, **Then** the task routes to the medium worker (next fastest available)
4. **Given** Stage 2 queue has 25 tasks (exceeds threshold of 20), **When** checking generator behavior, **Then** generators slow down their task creation rate and backpressure indicator appears

---

### User Story 3 - Track Worker Recovery and Load Rebalancing (Priority: P2)

A DevOps engineer observes a worker transition from unhealthy to degraded to healthy status over time. Once healthy, the orchestrator resumes assigning tasks to that worker, and the load automatically rebalances across the expanded pool.

**Why this priority**: Demonstrates system resilience and self-healing capabilities. Important for production reliability but not essential for initial value delivery.

**Independent Test**: Can be fully tested by waiting for or forcing a worker to become unhealthy, observing the 15-20 second recovery period, then verifying: (1) worker status transitions degraded → healthy in dashboard, (2) recent events logs the status change, (3) orchestrator resumes task assignment to recovered worker, (4) load distribution metrics show rebalancing.

**Acceptance Scenarios**:

1. **Given** a Stage 2 worker is unhealthy, **When** 15-20 seconds pass, **Then** the worker automatically recovers to healthy status and the dashboard updates the health indicator to green
2. **Given** a worker just recovered to healthy, **When** new tasks arrive, **Then** the orchestrator includes the recovered worker in load balancing decisions
3. **Given** 2 of 4 Stage 2 workers were unhealthy and just recovered, **When** checking task distribution over the next 30 seconds, **Then** tasks distribute more evenly across all 4 healthy workers

---

### User Story 4 - Analyze Performance Metrics by Priority Level (Priority: P2)

A DevOps engineer reviews the metrics dashboard to see average task completion times broken down by priority level (High, Medium, Low) and validates that high-priority tasks complete significantly faster than low-priority tasks.

**Why this priority**: Provides performance validation and insights for optimization. Valuable for tuning but not critical for initial system operation.

**Independent Test**: Can be fully tested by letting the pipeline process tasks for 2-3 minutes, then checking the metrics dashboard for: (1) average completion time for high-priority tasks, (2) average completion time for medium-priority tasks, (3) average completion time for low-priority tasks, (4) verification that high < medium < low completion times.

**Acceptance Scenarios**:

1. **Given** the pipeline has processed at least 20 tasks of each priority, **When** viewing the metrics dashboard, **Then** average completion times display for High, Medium, and Low priorities separately
2. **Given** high-priority tasks route to fast workers, **When** comparing average completion times, **Then** high-priority tasks complete 40-60% faster than low-priority tasks on average
3. **Given** viewing end-to-end throughput, **When** checking the metric, **Then** it displays tasks completed per minute across the entire pipeline

---

### User Story 5 - Monitor Individual Worker Details and Current Tasks (Priority: P3)

A DevOps engineer clicks on a worker in the dashboard and sees detailed metrics including worker ID, current status (idle/busy/failed), the specific task being processed (if busy) with its priority and elapsed time, plus health metrics (response time, completed task count, error rate).

**Why this priority**: Provides deep visibility for troubleshooting specific workers. Useful for advanced debugging but not required for basic monitoring.

**Independent Test**: Can be fully tested by selecting any worker in Stage 2 and verifying the detail card shows: (1) worker ID and status, (2) if busy, current task ID, priority level, and elapsed time, (3) health metrics including response time, tasks completed count, and error rate percentage.

**Acceptance Scenarios**:

1. **Given** a worker is currently processing a task, **When** viewing that worker's detail card, **Then** it shows task ID, priority level (High/Medium/Low), and elapsed processing time updating in real-time
2. **Given** a worker has completed 47 tasks with 5 errors, **When** viewing the detail card, **Then** it displays "47 tasks completed" and "10.6% error rate"
3. **Given** a worker is idle, **When** viewing the detail card, **Then** it shows status as "idle" with no current task information

---

### Edge Cases

- What happens when all Stage 2 workers become unhealthy simultaneously? The system should queue all tasks in Stage 2 input queue, generators should apply backpressure when queue exceeds 20, and Stage 1 should throttle task generation until workers recover.
- How does the system handle high-priority tasks when all fast workers are busy? The task should route to the next fastest available worker type (medium, then slow) rather than waiting indefinitely for a fast worker.
- What happens if a worker fails mid-task? The task should be marked as failed, the worker should transition to unhealthy status, and the task should re-enter the queue for retry by another worker.
- What happens when Stage 3 (Aggregator) workers are slower than Stage 2 output rate? Stage 2 output queue grows, but since Stage 3 is the final stage, no backpressure mechanism is needed unless specified.
- How does the system handle task priority inversion (slow worker processing high-priority task while fast worker is idle)? Once a task is assigned, it completes with that worker; priority only affects initial routing, not mid-task reassignment.
- What happens when generators create tasks faster than the pipeline can process during startup? Stage 1 output queue grows until Stage 2 queue exceeds 20 tasks, then backpressure activates and generators slow down.

## Requirements *(mandatory)*

### Functional Requirements

#### Pipeline Architecture

- **FR-001**: System MUST implement a three-stage processing pipeline with: Stage 1 (Generator) having 2 workers, Stage 2 (Processor) having 4 workers, and Stage 3 (Aggregator) having 2 workers
- **FR-002**: Each pipeline stage MUST have an input queue and an output queue for inter-stage communication
- **FR-003**: Stage 1 workers MUST generate computational tasks (find prime numbers in specified ranges) at a rate of 3-5 new tasks per 10 seconds
- **FR-004**: System MUST assign each generated task a priority level (High, Medium, or Low) randomly
- **FR-005**: Stage 1 output queue MUST feed into Stage 2 input queue automatically
- **FR-006**: Stage 2 output queue MUST feed into Stage 3 input queue automatically
- **FR-007**: Stage 3 workers MUST collect results and store them in memory (in-memory data structure)

#### Worker Capabilities and Performance

- **FR-008**: Stage 2 MUST have 4 workers with different processing capabilities: 2 fast workers (complete tasks in 2-3 seconds), 1 medium worker (complete tasks in 4-6 seconds), and 1 slow worker (complete tasks in 7-10 seconds)
- **FR-009**: Task processing duration MUST be determined by the computational range size with the following mappings: Fast workers process range 1-5000 (2-3 seconds), Medium workers process range 1-15000 (4-6 seconds), Slow workers process range 1-30000 (7-10 seconds). Generators MUST assign appropriate ranges based on worker capability to achieve target durations.
- **FR-010**: Workers MUST be implemented as .NET background services
- **FR-011**: All workers MUST process tasks from their stage's input queue and place results in their stage's output queue
- **FR-011.1**: Workers MUST handle task failures by marking task status as Failed and returning task to Stage 2 input queue for retry by another healthy worker
- **FR-011.2**: Tasks that fail 3 consecutive times MUST be marked as permanently failed and moved to dead letter collection (in-memory) for post-mortem analysis
- **FR-011.3**: Failed task events MUST appear in recent events panel with failure reason in metadata

#### Health Monitoring

- **FR-012**: Every worker MUST report health status every 5 seconds
- **FR-013**: Health status MUST include: status enum (healthy, degraded, unhealthy), response time (processing duration in milliseconds), tasks completed count, error rate percentage, consecutive failures count, last success timestamp, last failure timestamp, and circuit breaker state (see data-model.md HealthStatus entity for complete definition)
- **FR-014**: Workers MUST simulate random failures with a 10% probability to generate realistic error rates
- **FR-015**: Workers MUST randomly transition between health states (healthy ↔ degraded ↔ unhealthy) with 10% failure probability to simulate real-world conditions
- **FR-016**: The orchestrator MUST track and store current health status for all workers across all pipeline stages
- **FR-017**: Health checks MUST run on a separate timer independent of task processing

#### Intelligent Scheduling and Load Balancing

- **FR-018**: The orchestrator MUST route tasks from Stage 2 input queue to workers based on: (1) worker health status, (2) worker current load (idle vs busy), and (3) task priority level
- **FR-019**: Unhealthy workers MUST NOT receive new task assignments until they recover to healthy or degraded status
- **FR-020**: High-priority tasks MUST route to the fastest available healthy worker, bypassing the queue if necessary
- **FR-021**: Medium and low-priority tasks MUST route to healthy workers using load balancing (distribute evenly among available idle workers)
- **FR-022**: Load balancing MUST prioritize idle workers over busy workers when assigning tasks
- **FR-023**: If all fast workers are busy or unhealthy, high-priority tasks MUST route to medium-speed workers, then slow workers as fallback

#### Backpressure and Flow Control

- **FR-024**: System MUST monitor Stage 2 input queue depth continuously
- **FR-025**: When Stage 2 input queue exceeds 20 tasks, Stage 1 generators MUST slow down their task creation rate (backpressure mechanism)
- **FR-026**: When Stage 2 input queue drops below 15 tasks, Stage 1 generators MUST resume normal task creation rate
- **FR-027**: Backpressure status MUST be visible in the dashboard

#### Graceful Shutdown

- **FR-065**: System MUST implement graceful shutdown process that closes channels stage-by-stage (Stage 1 → Stage 2 → Stage 3)
- **FR-066**: During shutdown, queue depths MUST synchronize with actual channel counts to display accurate values
- **FR-067**: All queue depth counters MUST reset to 0 when shutdown completes
- **FR-068**: Workers MUST update health status to Healthy during graceful exit on all code paths (ChannelClosedException, OperationCanceledException)
- **FR-069**: Worker heartbeat timestamps MUST update during shutdown health reset to prevent HealthMonitor false positives
- **FR-070**: HealthMonitor MUST skip health checks when pipeline state is ShuttingDown or Stopped
- **FR-071**: Throughput metrics MUST clear when pipeline state transitions to ShuttingDown or Stopped
- **FR-072**: Throughput calculation MUST return 0.0 when pipeline state is not Running

#### Worker Recovery

- **FR-028**: Unhealthy workers MUST automatically attempt recovery after 15-20 seconds
- **FR-029**: Recovery process MUST transition worker from unhealthy → degraded → healthy over time
- **FR-030**: Once a worker recovers to healthy status, the orchestrator MUST resume assigning tasks to that worker
- **FR-031**: Worker recovery MUST NOT require manual intervention
- **FR-031.1**: System MUST implement circuit breaker pattern for worker recovery with states: Closed (healthy/degraded), Open (unhealthy), HalfOpen (testing recovery)
- **FR-031.2**: Circuit breaker state transitions MUST follow: Closed→Open (after 3 consecutive failures), Open→HalfOpen (after 15-20 second timeout), HalfOpen→Closed (after 1 successful health probe), HalfOpen→Open (if probe fails)
- **FR-031.3**: Workers in Open state (unhealthy) MUST NOT receive task assignments until circuit transitions to HalfOpen or Closed

#### REST API

- **FR-032**: System MUST provide a simple REST API endpoint for manually injecting tasks (optional for demo purposes)
- **FR-033**: API endpoint MUST accept task parameters: priority level and computational range size
- **FR-034**: Manually injected tasks MUST enter Stage 1 output queue (or Stage 2 input queue directly) and flow through the pipeline normally

### Blazor GUI Requirements

#### Pipeline Visualization

- **FR-035**: Dashboard MUST display three pipeline stages as connected boxes with directional flow arrows
- **FR-036**: Each stage box MUST display: stage name, worker count, current input queue depth (number of tasks waiting), workers grid showing individual worker status, and stage throughput (tasks per minute)
- **FR-037**: Worker status indicators MUST use visual symbols: 🟢 for healthy, 🟡 for degraded, 🔴 for unhealthy
- **FR-038**: Stage throughput MUST calculate tasks completed per minute for that specific stage

#### Worker Detail Cards

- **FR-039**: Each worker MUST have a detail card showing: worker ID, current status (idle/busy/failed), current task details (if busy), and health metrics
- **FR-040**: For busy workers, detail card MUST show: task ID, priority level, and elapsed processing time
- **FR-041**: Health metrics MUST display: average response time, total tasks completed, and error rate percentage
- **FR-042**: Worker detail cards MUST update every 2 seconds via SignalR without page refresh

#### Priority Queue Visualization

- **FR-043**: Dashboard MUST display Stage 2 input queue with pending tasks visible
- **FR-044**: Priority queue visualization MUST color-code tasks by priority: red for High, yellow for Medium, blue for Low
- **FR-045**: Queue visualization MUST show task count by priority level

#### Real-Time Metrics Dashboard

- **FR-046**: Dashboard MUST display end-to-end pipeline throughput (tasks completed per minute across all stages)
- **FR-047**: Dashboard MUST display average task completion time segmented by priority level (High, Medium, Low)
- **FR-048**: Dashboard MUST display total count of healthy vs unhealthy workers across all pipeline stages
- **FR-049**: Dashboard MUST indicate bottleneck stages using queue pressure thresholds: Warning level at 60-89% queue capacity (yellow), Critical level at 90-100% queue capacity (red)
- **FR-049.1**: Stage 1 bottleneck detection MUST check output queue pressure only
- **FR-049.2**: Stage 2 bottleneck detection MUST check both input AND output queue pressure, displaying whichever is higher
- **FR-049.3**: Stage 3 bottleneck detection MUST check input queue pressure only
- **FR-049.4**: Queue background colors MUST align with bottleneck thresholds: green < 60%, yellow 60-89%, red >= 90%
- **FR-050**: All metrics MUST update every 2 seconds via SignalR

#### Recent Events Panel

- **FR-051**: Dashboard MUST display a recent events panel showing the last 20-30 events
- **FR-052**: Events MUST include: worker health state changes (with timestamp, worker ID, old state, new state), task completions (with timestamp, task ID, duration, worker ID), and load balancing decisions (with timestamp, task ID, assigned worker ID, reason)
- **FR-053**: Events MUST display in reverse chronological order (newest first)
- **FR-054**: Events panel MUST auto-scroll to show newest events

#### Live Performance Chart

- **FR-055**: Dashboard MUST display a live line chart showing pipeline throughput over the last 60 seconds
- **FR-056**: Chart MUST update every 2 seconds with new data points
- **FR-057**: Chart MUST use a sliding time window (oldest data points drop off as new ones are added)

#### SignalR Real-Time Updates

- **FR-058**: All dashboard updates MUST occur via SignalR connections without requiring page refresh
- **FR-059**: SignalR hub MUST broadcast updates every 2 seconds to all connected clients
- **FR-060**: Dashboard MUST automatically reconnect if SignalR connection drops

### Data Storage and Dependencies

- **FR-061**: All task queues MUST be stored in-memory using thread-safe data structures (e.g., ConcurrentQueue)
- **FR-062**: All worker health data MUST be stored in-memory using thread-safe collections
- **FR-063**: All completed task results MUST be stored in-memory (no database or external storage)
- **FR-064**: System MUST NOT depend on external services, databases, or message queues

### Service Registration Contract
- **REG-001**: MUST define serviceId, version, endpoints, availabilityTier, heartbeatIntervalSeconds, maxMissedHeartbeats for worker registration
- **REG-002**: Worker registration MUST be idempotent (repeat calls do not create duplicate worker records)
- **REG-003**: Re-registration after worker recovery MUST reset missedHeartbeatsCount atomically
- **REG-004**: Worker deregistration (if worker permanently fails) MUST emit audit event with reason code

### Heartbeat Parameters
- **HB-001**: heartbeatIntervalSeconds MUST be 5 seconds for all workers
- **HB-002**: Jitter of ±10% MUST be applied to heartbeat intervals to avoid synchronized bursts across 8 workers
- **HB-003**: maxMissedHeartbeats MUST be 3 (worker marked unhealthy after missing 3 consecutive heartbeats)
- **HB-004**: Heartbeat response MUST include status (healthy/degraded/unhealthy) and latencyMs

### Circuit Breaker Configuration
- **CB-001**: MUST define failureThreshold=3, openDurationSeconds=15, halfOpenProbeCount=1 for worker task assignment circuit breaker
- **CB-002**: Open state (worker unhealthy) MUST prevent task assignments but allow health status checks
- **CB-003**: Successful health probe in half-open state (degraded) MUST reset consecutive failure count
- **CB-004**: Metrics MUST record circuit breaker state transitions for each worker

### Re-Registration Flow
- **RR-001**: Worker recovery process MUST query current worker status before re-registering
- **RR-002**: If status = degraded, refresh MUST reset error counters without creating new worker record
- **RR-003**: If status = unhealthy, full recovery sequence MUST execute (unhealthy → degraded → healthy)
- **RR-004**: Recovery flow MUST be safe under concurrent worker restarts

### Observability & Metrics
- **OBS-001**: MUST emit structured logs with correlationId, workerId, stage, action, outcome, latencyMs
- **OBS-002**: Metrics MUST include: heartbeat_success_total, heartbeat_miss_total, circuit_breaker_state, task_assignment_decisions, queue_depth_by_stage, throughput_by_stage_per_minute
- **OBS-003**: Dashboard MUST surface task completion latency P95 by priority level and worker failure reasons

### ACID & Data Integrity
- **DATA-001**: Worker health status updates MUST be atomic operations (no partial state updates)
- **DATA-002**: Concurrent heartbeat updates from same worker MUST not produce incorrect missed count
- **DATA-003**: Task queue enqueue/dequeue operations MUST be thread-safe
- **DATA-004**: Event log entries MUST be immutable (append-only for recent events panel)

### Key Entities

- **Pipeline Stage**: Represents one of three processing stages (Generator, Processor, Aggregator) with input queue, output queue, worker pool, and throughput metrics
- **Worker**: Represents a processing unit with unique ID, stage assignment, capability level (fast/medium/slow for Stage 2), health status, current task (if busy), and performance metrics
- **Task**: Represents a computational job with unique ID, priority level (High/Medium/Low), computational parameters (prime number range), creation timestamp, assignment timestamp, and completion timestamp
- **Health Status**: Represents worker health with status enum (healthy/degraded/unhealthy), response time, tasks completed count, error rate, and last heartbeat timestamp
- **Queue**: Represents a task queue with maximum depth threshold, current depth, and thread-safe enqueue/dequeue operations
- **Event**: Represents a system event (worker state change, task completion, load balancing decision) with timestamp, event type, entity ID, and description

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Users can view real-time pipeline status within 1 second of opening the dashboard (all three stages, workers, and metrics visible)
- **SC-002**: High-priority tasks route to fastest available healthy worker within 500 milliseconds of entering Stage 2 queue
- **SC-003**: System maintains pipeline flow with at least 60% of workers healthy at any given time during 10-minute observation period
- **SC-004**: Backpressure activates within 2 seconds when Stage 2 queue exceeds 20 tasks, reducing Stage 1 generation rate by at least 40%
- **SC-005**: Unhealthy workers recover to healthy status within 15-20 seconds without manual intervention in 95% of simulated failure cases
- **SC-006**: Dashboard updates all metrics and visualizations within 2-second intervals via SignalR with zero page refreshes required
- **SC-007**: Average task completion time for high-priority tasks is 40-60% faster than low-priority tasks over 100-task sample
- **SC-008**: System correctly identifies bottleneck stages with Warning (60-89%) and Critical (90-100%) severity levels within 2 seconds of condition occurring
- **SC-015**: Graceful shutdown completes within 30 seconds with all queue depths showing 0 and all workers showing Healthy status
- **SC-016**: Queue depth counters synchronize with actual channel counts during shutdown with < 1 second lag
- **SC-017**: Throughput metrics show 0.0 tasks/min within 2 seconds of shutdown initiation
- **SC-018**: Worker health status updates to Healthy during graceful exit in 100% of shutdown scenarios
- **SC-009**: Load balancing distributes tasks evenly (within 20% variance) across all healthy workers of same capability level over 5-minute period
- **SC-010**: Recent events panel displays all critical state changes (worker health transitions, task completions, routing decisions) within 2 seconds of occurrence
- **SC-011**: System processes end-to-end pipeline throughput of at least 15 tasks per minute with all workers healthy
- **SC-012**: 0 data inconsistencies in concurrent task queue operations during stress test with 50 concurrent task submissions
- **SC-013**: Circuit breaker transitions validated in automated test (Closed→Open→HalfOpen→Closed) for worker recovery within 20 seconds total cycle
- **SC-014**: Worker re-registration after simulated failure completes within 1 second and resets health metrics correctly

## Implementation Status

**Status**: ✅ COMPLETED  
**Implementation Date**: December 9-10, 2025  
**Version**: v1.0.0

### Completed Features

All Phase 3 (User Story 1) requirements have been fully implemented and tested:

✅ **Core Pipeline**: 4-stage processing pipeline with dynamic stage connections  
✅ **Real-Time Dashboard**: Blazor Server with SignalR updates every 2 seconds  
✅ **Worker Health**: Three-tier visual differentiation (Generator/Fast/Slow) with emoji icons  
✅ **Bottleneck Detection**: Dynamic detection across all stages with Warning/Critical severity  
✅ **Throughput Metrics**: Per-stage and global throughput tracking with 60-second rolling window  
✅ **Graceful Shutdown**: Stage-by-stage channel closure with queue synchronization  
✅ **Visual Feedback**: Color-coded gradients blending worker type + health status  

### Key Implementation Highlights

1. **Startup Deadlock Fixed**: Removed synchronous Task.WaitAll() blocking
2. **Configuration Refactored**: Separated ActionName from StageName with validation
3. **Throughput Tracking**: Fixed null MetricsCollector and added recording to all actions
4. **Pipeline Flow**: Added output queue writes to AggregateResultsAction
5. **Worker Differentiation**: Three-tier visual system with CSS gradients and emoji icons
6. **Bottleneck Visualization**: Unified color scheme across all queue displays
7. **Graceful Shutdown**: Complete implementation with queue depth synchronization

See [implementation.md](implementation.md) for detailed technical documentation.
