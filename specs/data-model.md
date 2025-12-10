# Data Model: Intelligent Pipeline Orchestrator

**Feature**: 001-pipeline-orchestrator  
**Phase**: 1 (Design & Contracts)  
**Date**: December 9, 2025

## Overview

This document defines all data entities used in the Intelligent Pipeline Orchestrator. Models are designed to be technology-agnostic representations that align with functional requirements from the specification.

---

## Core Entities

### 1. PipelineTask

Represents a computational job flowing through the pipeline.

**Attributes**:
- **TaskId** (string): Unique identifier (GUID format)
- **Priority** (enum): High | Medium | Low
- **ComputationalRange** (object): { Start: int, End: int } - prime number range
- **CreatedAt** (DateTime): Timestamp when task was generated
- **AssignedAt** (DateTime?): Timestamp when task was assigned to worker (nullable)
- **CompletedAt** (DateTime?): Timestamp when task processing completed (nullable)
- **AssignedWorkerId** (string?): ID of worker processing this task (nullable)
- **Status** (enum): Pending | Assigned | Completed | Failed
- **Result** (object?): { PrimeCount: int, Primes: List<int> } - computation result (nullable until completed)

**Validation Rules**:
- TaskId must be unique across all tasks
- ComputationalRange.End must be >= ComputationalRange.Start
- Priority must be one of three valid values
- Timestamps must follow temporal order: CreatedAt <= AssignedAt <= CompletedAt

**State Transitions**:
```
Pending → Assigned (when orchestrator assigns to worker)
Assigned → Completed (when worker finishes successfully)
Assigned → Failed (when worker encounters error or becomes unhealthy mid-task)
Failed → Pending (when task re-enters queue for retry)
```

**Relationships**:
- Belongs to exactly one PipelineStage at any time (Stage 1 → Stage 2 → Stage 3)
- Assigned to at most one WorkerInfo during processing
- Generates one PipelineEvent when assigned and one when completed

---

### 2. WorkerInfo

Represents a processing unit (worker) in one of the three pipeline stages.

**Attributes**:
- **WorkerId** (string): Unique identifier (e.g., "Generator-1", "Processor-Fast-1")
- **StageId** (enum): Stage1_Generator | Stage2_Processor | Stage3_Aggregator
- **CapabilityLevel** (enum): Fast | Medium | Slow | NotApplicable (only relevant for Stage 2)
- **HealthStatus** (HealthStatus): Current health state (see HealthStatus entity)
- **CurrentTask** (PipelineTask?): Task currently being processed (nullable if idle)
- **TasksCompletedCount** (int): Total tasks completed since startup
- **TotalErrorCount** (int): Total errors encountered
- **AverageProcessingTimeMs** (double): Rolling average of task completion times
- **LastHeartbeatAt** (DateTime): Timestamp of last successful heartbeat
- **RegisteredAt** (DateTime): Timestamp when worker started

**Validation Rules**:
- WorkerId must be unique across all workers
- CapabilityLevel only valid for Stage2_Processor workers
- TasksCompletedCount and TotalErrorCount must be non-negative
- LastHeartbeatAt must be <= current time
- ErrorRate calculated as: TotalErrorCount / (TasksCompletedCount + TotalErrorCount)

**State Transitions** (for CurrentTask):
```
null (idle) → PipelineTask (busy) → null (idle)
```

**Relationships**:
- Belongs to exactly one PipelineStage
- May have zero or one CurrentTask at any time
- Generates PipelineEvents on health state changes, task assignments, and completions

**Derived Properties**:
- **IsIdle** (bool): CurrentTask == null
- **IsBusy** (bool): CurrentTask != null
- **ErrorRate** (double): TotalErrorCount / Math.Max(1, TasksCompletedCount + TotalErrorCount)

---

### 3. HealthStatus

Represents the current health state of a worker.

**Attributes**:
- **State** (enum): Healthy | Degraded | Unhealthy
- **ResponseTimeMs** (double): Most recent task processing duration in milliseconds
- **ConsecutiveFailures** (int): Number of consecutive errors (resets on success)
- **LastSuccessAt** (DateTime?): Timestamp of last successful operation
- **LastFailureAt** (DateTime?): Timestamp of last failed operation
- **LastTransitionAt** (DateTime): When state last changed
- **CircuitBreakerState** (enum): Closed | Open | HalfOpen

**Validation Rules**:
- ConsecutiveFailures must be non-negative
- CircuitBreakerState maps to State:
  - Closed → Healthy/Degraded
  - Open → Unhealthy
  - HalfOpen → Degraded (testing recovery)

**State Transitions**:
```
Healthy → Degraded (1 failure)
Degraded → Unhealthy (2 more failures, total 3)
Unhealthy → Degraded (after 15s + 1 success, HalfOpen)
Degraded → Healthy (2 consecutive successes)
```

**Relationships**:
- Owned by exactly one WorkerInfo
- Each state change generates a PipelineEvent

---

### 4. PipelineStage

Represents one of three processing stages in the pipeline.

**Attributes**:
- **StageId** (enum): Stage1_Generator | Stage2_Processor | Stage3_Aggregator
- **Name** (string): "Generator" | "Processor" | "Aggregator"
- **WorkerCount** (int): Number of workers assigned to this stage
- **InputQueueDepth** (int): Current number of tasks waiting in input queue
- **OutputQueueDepth** (int): Current number of tasks in output queue
- **ThroughputPerMinute** (double): Tasks completed in last 60 seconds
- **Workers** (List<WorkerInfo>): All workers assigned to this stage

**Validation Rules**:
- StageId must be unique (only 3 stages exist)
- WorkerCount must match Workers.Count
- QueueDepth values must be non-negative

**Relationships**:
- Contains multiple WorkerInfo instances
- Has one input queue (Channel<PipelineTask>)
- Has one output queue (Channel<PipelineTask>)
- Stage1.OutputQueue connects to Stage2.InputQueue
- Stage2.OutputQueue connects to Stage3.InputQueue

**Derived Properties**:
- **HealthyWorkerCount** (int): Workers where HealthStatus.State == Healthy
- **BusyWorkerCount** (int): Workers where CurrentTask != null
- **IdleWorkerCount** (int): Workers where CurrentTask == null && HealthStatus.State != Unhealthy

---

### 5. PipelineEvent

Represents a significant occurrence in the system (for recent events panel).

**Attributes**:
- **EventId** (string): Unique identifier (GUID format)
- **Timestamp** (DateTime): When event occurred
- **EventType** (enum): WorkerHealthChange | TaskAssigned | TaskCompleted | LoadBalancingDecision | BackpressureActivated | BackpressureDeactivated
- **WorkerId** (string?): Involved worker (nullable for system-wide events)
- **TaskId** (string?): Involved task (nullable for health events)
- **Description** (string): Human-readable summary
- **Metadata** (Dictionary<string, object>): Additional context (e.g., old/new health state, routing reason)

**Validation Rules**:
- Timestamp must be <= current time
- WorkerId must reference existing worker (if not null)
- TaskId must reference existing task (if not null)

**Event Types and Required Fields**:
- **WorkerHealthChange**: WorkerId (required), Metadata contains { OldState, NewState }
- **TaskAssigned**: WorkerId (required), TaskId (required), Metadata contains { Priority, Reason }
- **TaskCompleted**: WorkerId (required), TaskId (required), Metadata contains { DurationMs, Success }
- **LoadBalancingDecision**: WorkerId (required), TaskId (required), Metadata contains { Reason }
- **BackpressureActivated**: Metadata contains { QueueDepth, Threshold }
- **BackpressureDeactivated**: Metadata contains { QueueDepth, ResumeThreshold }

**Relationships**:
- References zero or one WorkerInfo
- References zero or one PipelineTask
- Displayed in RecentEventsPanel (last 20-30 events)

---

### 6. QueueMetrics

Represents metrics for a pipeline queue (input/output queues between stages).

**Attributes**:
- **QueueId** (string): Identifier (e.g., "Stage1_Output", "Stage2_Input")
- **CurrentDepth** (int): Number of tasks currently in queue
- **MaxDepth** (int): Maximum depth observed in last 60 seconds
- **EnqueueCount** (int): Total tasks enqueued since startup
- **DequeueCount** (int): Total tasks dequeued since startup
- **AverageWaitTimeMs** (double): Average time tasks spend in queue
- **LastEnqueueAt** (DateTime?): Timestamp of last enqueue operation
- **LastDequeueAt** (DateTime?): Timestamp of last dequeue operation

**Validation Rules**:
- CurrentDepth must be >= 0
- EnqueueCount must be >= DequeueCount (can't dequeue more than enqueued)
- MaxDepth must be >= CurrentDepth

**Derived Properties**:
- **IsEmpty** (bool): CurrentDepth == 0
- **IsFull** (bool): CurrentDepth >= MaxCapacity (if bounded)

**Relationships**:
- Each PipelineStage has two QueueMetrics: one for input, one for output

---

### 7. PipelineStateSnapshot

Represents a complete snapshot of pipeline state at a moment in time (broadcast via SignalR).

**Attributes**:
- **Timestamp** (DateTime): When snapshot was captured
- **Stages** (List<PipelineStageSnapshot>): State of all three stages
- **TotalThroughputPerMinute** (double): End-to-end tasks completed
- **TotalHealthyWorkers** (int): Count of healthy workers across all stages
- **TotalUnhealthyWorkers** (int): Count of unhealthy workers across all stages
- **BottleneckStageId** (enum?): Stage with highest queue depth (nullable if no bottleneck)
- **BackpressureActive** (bool): Whether backpressure is currently applied
- **RecentEvents** (List<PipelineEvent>): Last 20-30 events
- **ThroughputHistory** (List<ThroughputDataPoint>): Last 60 seconds of throughput data

**Nested Types**:

**PipelineStageSnapshot**:
- StageId (enum)
- Name (string)
- WorkerCount (int)
- HealthyWorkerCount (int)
- InputQueueDepth (int)
- OutputQueueDepth (int)
- ThroughputPerMinute (double)
- Workers (List<WorkerSnapshot>)

**WorkerSnapshot**:
- WorkerId (string)
- HealthState (enum)
- IsIdle (bool)
- CurrentTaskId (string?)
- CurrentTaskPriority (enum?)
- CurrentTaskElapsedMs (double?)
- TasksCompleted (int)
- ErrorRate (double)
- AverageProcessingTimeMs (double)

**ThroughputDataPoint**:
- Timestamp (DateTime)
- TasksCompleted (int)

**Validation Rules**:
- Stages.Count must be exactly 3
- ThroughputHistory must contain at most 30 data points (last 60s with 2s intervals)

**Usage**:
- Broadcast via SignalR every 2 seconds to all connected dashboard clients
- Blazor components render UI based on this snapshot

---

### 8. WorkerCapability (Enum)

Defines processing speed categories for Stage 2 workers.

**Values**:
- **Fast**: Completes tasks in 2-3 seconds
- **Medium**: Completes tasks in 4-6 seconds
- **Slow**: Completes tasks in 7-10 seconds
- **NotApplicable**: For Stage 1 and Stage 3 workers (not used in scheduling)

**Usage**:
- Orchestrator filters workers by capability when assigning high-priority tasks
- Configures task computational ranges to achieve target processing times

---

### 9. TaskPriority (Enum)

Defines urgency levels for tasks.

**Values**:
- **High**: Routes to fastest available healthy worker, bypasses queue if necessary
- **Medium**: Standard round-robin load balancing among healthy workers
- **Low**: Standard round-robin load balancing among healthy workers

**Usage**:
- Assigned randomly by Stage 1 generators (33% each)
- Influences orchestrator's worker selection algorithm
- Displayed in UI with color coding (red/yellow/blue)

---

### 10. PipelineConfig (Configuration)

Defines system parameters loaded from appsettings.json.

**Attributes**:
- **Stage1WorkerCount** (int): Number of generator workers (default: 2)
- **Stage2WorkerCount** (int): Number of processor workers (default: 4)
- **Stage3WorkerCount** (int): Number of aggregator workers (default: 2)
- **Stage2FastWorkerCount** (int): Number of fast processors (default: 2)
- **Stage2MediumWorkerCount** (int): Number of medium processors (default: 1)
- **Stage2SlowWorkerCount** (int): Number of slow processors (default: 1)
- **TaskGenerationIntervalMs** (int): Delay between task generations (default: 2000)
- **HealthCheckIntervalMs** (int): Heartbeat interval (default: 5000)
- **HealthCheckJitterPercent** (double): Jitter for heartbeats (default: 10.0)
- **MaxMissedHeartbeats** (int): Failures before unhealthy (default: 3)
- **BackpressureThreshold** (int): Stage 2 queue depth to activate backpressure (default: 3, intentionally low for demo visibility)
- **BackpressureResumeThreshold** (int): Queue depth to deactivate backpressure (default: 2, intentionally low for demo visibility)
- **WorkerFailureProbability** (double): Chance of simulated failure (default: 0.10)
- **WorkerRecoveryDelayMs** (int): Time before recovery attempt (default: 17500)
- **SignalRBroadcastIntervalMs** (int): Dashboard update frequency (default: 2000)
- **MaxRecentEvents** (int): Event history size (default: 30)
- **ThroughputHistorySeconds** (int): Chart time window (default: 60)

**Validation Rules**:
- Stage2FastWorkerCount + Stage2MediumWorkerCount + Stage2SlowWorkerCount must equal Stage2WorkerCount
- All intervals must be positive
- WorkerFailureProbability must be between 0.0 and 1.0
- MaxMissedHeartbeats must be >= 3 (per constitution)

---

## Entity Relationships Diagram

```
PipelineConfig
    |
    v
PipelineStage (3 instances: Stage1, Stage2, Stage3)
    |
    ├─> InputQueue: Channel<PipelineTask>
    ├─> OutputQueue: Channel<PipelineTask>
    ├─> QueueMetrics (input)
    ├─> QueueMetrics (output)
    └─> Workers: List<WorkerInfo>
            |
            ├─> HealthStatus
            ├─> CurrentTask: PipelineTask?
            └─> generates -> PipelineEvent

PipelineTask
    |
    ├─> flows through: Stage1 -> Stage2 -> Stage3
    ├─> assigned to: WorkerInfo
    └─> generates -> PipelineEvent (on assign, complete)

PipelineStateSnapshot (broadcast via SignalR)
    |
    ├─> Stages: List<PipelineStageSnapshot>
    ├─> RecentEvents: List<PipelineEvent>
    └─> ThroughputHistory: List<ThroughputDataPoint>
```

---

## Aggregates and Boundaries

### Pipeline Aggregate
**Root**: PipelineOrchestrator  
**Contains**: All PipelineStages, all Workers, all Queues  
**Responsibilities**: Task routing, worker selection, backpressure management

### Worker Aggregate
**Root**: WorkerInfo  
**Contains**: HealthStatus, CurrentTask reference  
**Responsibilities**: Task processing, health reporting, state transitions

### Event Aggregate
**Root**: EventLog (in-memory collection)  
**Contains**: List<PipelineEvent>  
**Responsibilities**: Event recording, sliding window maintenance

---

## Data Invariants

1. **Task Uniqueness**: No two tasks can have the same TaskId
2. **Worker Assignment**: A task can be assigned to at most one worker at a time
3. **Queue Conservation**: Total tasks = (in Stage1 + in Stage2 + in Stage3 + completed)
4. **Health Consistency**: Worker health state must match circuit breaker state
5. **Temporal Ordering**: Task timestamps must respect CreatedAt <= AssignedAt <= CompletedAt
6. **Worker Count**: PipelineStage.WorkerCount must equal actual Workers.Count
7. **Capability Constraint**: Only Stage2_Processor workers have CapabilityLevel != NotApplicable
8. **Event History Bounds**: RecentEvents never exceeds MaxRecentEvents (30)

---

## Data Flow

```
1. Generator Worker creates PipelineTask
2. Task enters Stage1.OutputQueue (= Stage2.InputQueue)
3. Orchestrator dequeues task from Stage2.InputQueue
4. Orchestrator selects WorkerInfo based on Priority + CapabilityLevel
5. Worker receives task, updates WorkerInfo.CurrentTask
6. Worker processes task (prime number calculation)
7. Worker completes task, updates TasksCompletedCount
8. Task enters Stage2.OutputQueue (= Stage3.InputQueue)
9. Aggregator Worker dequeues task from Stage3.InputQueue
10. Aggregator stores result in-memory
11. Task marked as Completed
12. PipelineEvent generated and broadcast via SignalR
```

---

## Persistence Strategy

**All data is in-memory only** (per Article I - Architectural Simplicity):
- **Tasks**: Held in Channel<PipelineTask> queues, no persistence
- **Worker State**: Stored in ConcurrentDictionary<WorkerId, WorkerInfo>
- **Events**: Stored in ConcurrentQueue<PipelineEvent> with fixed size (30)
- **Metrics**: Calculated on-demand from worker state, no historical storage beyond 60s
- **Configuration**: Loaded from appsettings.json at startup, cached in memory

**Restart Behavior**:
- All in-flight tasks lost
- All metrics reset to zero
- Workers re-register and start fresh
- No state recovery needed (acceptable for demo)

---

**Data Model Complete** ✅  
All entities defined with validation rules, relationships, and state transitions.  
Ready for contract generation.
