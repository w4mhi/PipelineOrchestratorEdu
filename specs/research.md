# Research: Intelligent Pipeline Orchestrator

**Feature**: 001-pipeline-orchestrator  
**Phase**: 0 (Outline & Research)  
**Date**: December 9, 2025

## Purpose

This document consolidates research findings and design decisions for implementing the Intelligent Pipeline Orchestrator. All technical unknowns from the specification have been researched and resolved with concrete decisions, rationale, and alternatives considered.

---

## Research Tasks Completed

### 1. Thread-Safe Queue Implementation for Pipeline Stages

**Decision**: Use `System.Threading.Channels.Channel<T>` for inter-stage queues and `System.Collections.Concurrent.ConcurrentQueue<T>` for priority-based task holding.

**Rationale**:
- **Channels** provide bounded/unbounded capacity with built-in backpressure support (readers block when empty, writers block when full)
- Channels support async/await patterns natively, making them ideal for background services
- **ConcurrentQueue** works well for the orchestrator's internal priority queue where we need manual dequeue based on worker capability
- Both are lock-free for high performance and thread-safe by design
- .NET 9 includes performance improvements to Channel<T> for high-throughput scenarios

**Alternatives Considered**:
- **BlockingCollection<T>**: Older synchronous API, less efficient for async patterns, blocking calls tie up threads
- **Manual locking with List<T>**: Error-prone, requires careful lock management, slower than lock-free collections
- **Third-party libraries (MediatR, Dataflow)**: Adds unnecessary complexity for a demo, violates Article I (simplicity)

**Implementation Notes**:
- Stage 1 output → Stage 2 input: `Channel<PipelineTask>` with capacity 50 (unbounded for demo)
- Stage 2 output → Stage 3 input: `Channel<PipelineTask>` with capacity 50
- Orchestrator priority queue: `ConcurrentDictionary<TaskPriority, ConcurrentQueue<PipelineTask>>` for O(1) priority lookups

---

### 2. Real-Time Blazor SignalR Update Pattern

**Decision**: Use strongly-typed Hub with background service broadcasting state snapshots every 2 seconds.

**Rationale**:
- **Strongly-typed Hub** (`Hub<IPipelineClient>`) provides compile-time safety and IntelliSense for client methods
- **Periodic broadcasting**: A single `IHostedService` collects state from all workers/orchestrator and sends one consolidated update every 2s
- Avoids spamming clients with individual events (e.g., 8 workers × 5-second heartbeats = 96 messages/minute vs 30 consolidated snapshots/minute)
- Snapshot approach ensures UI always reflects current state even if individual events are missed
- SignalR automatic reconnection handles temporary network issues

**Alternatives Considered**:
- **Event-driven updates**: Send SignalR message on every state change (worker health, task completion, etc.) - rejected due to message spam (100+ msgs/min) and potential client overwhelm
- **Client polling**: Dashboard polls REST API every 2s - rejected due to higher latency, more server load, no true real-time feel
- **Server-Sent Events (SSE)**: One-way only, no fallback transports like WebSockets, less robust than SignalR
- **gRPC streaming**: Overkill for demo, requires HTTP/2, less browser-friendly than SignalR

**Implementation Notes**:
```csharp
public interface IPipelineClient
{
    Task ReceivePipelineState(PipelineStateSnapshot snapshot);
}

public class BroadcastService : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            PipelineStateSnapshot snapshot = CollectCurrentState();
            await _hubContext.Clients.All.ReceivePipelineState(snapshot);
            await Task.Delay(2000, stoppingToken);
        }
    }
}
```

---

### 3. Worker Background Service Lifecycle Management

**Decision**: Implement workers as `BackgroundService` with graceful shutdown support and configurable worker counts via `IOptions<PipelineConfig>`.

**Rationale**:
- **BackgroundService**: .NET's built-in pattern for long-running services, integrates with DI and hosting lifetime
- **Scoped Services**: Each worker gets its own DI scope for isolated state
- **CancellationToken**: Respects application shutdown signals (Ctrl+C, SIGTERM) for clean termination
- **IOptions pattern**: Allows runtime configuration changes (worker counts, generation rates) via appsettings.json
- Workers register themselves with orchestrator on startup via constructor injection

**Alternatives Considered**:
- **Manual Thread management**: Requires explicit thread creation, no built-in DI support, harder to test
- **Task.Run in Program.cs**: No lifecycle management, difficult to cancel/shutdown cleanly
- **IHostedService directly**: More boilerplate than BackgroundService (which inherits from IHostedService)
- **Hangfire/Quartz.NET**: External job schedulers add complexity, unnecessary for in-process workers

**Implementation Notes**:
- Register workers: `services.AddHostedService<GeneratorWorker>()` (2 instances for Stage 1)
- Configuration: `appsettings.json` contains `PipelineConfig` section with worker counts, intervals, thresholds
- Each worker maintains internal state: `WorkerId`, `HealthStatus`, `TasksCompleted`, `ErrorRate`

---

### 4. Health Monitoring and Circuit Breaker Pattern

**Decision**: Implement health checks using a centralized `HealthMonitorService` with periodic polling and state machine for health transitions (healthy ↔ degraded ↔ unhealthy).

**Rationale**:
- **Centralized monitoring**: Single service polls all workers every 5s, avoids distributed coordination
- **State machine**: Clear transitions with hysteresis (requires multiple failures to degrade, time-based recovery)
- **Circuit breaker**: Unhealthy workers enter "open" state (no task assignments) for 15s, then "half-open" (test probe), then "closed" (healthy)
- **Random simulation**: Workers use `Random.Next(100) < 10` for 10% failure probability, transitions happen probabilistically

**Alternatives Considered**:
- **ASP.NET Core Health Checks**: Designed for HTTP endpoints (liveness/readiness), not for in-process worker state management
- **Self-reporting workers**: Each worker reports own health - harder to coordinate, no central view
- **Polly circuit breaker**: External library, overkill for simple state machine, adds dependency
- **Manual state flags**: No structured transitions, error-prone, harder to test

**Implementation Notes**:
```csharp
public enum HealthState { Healthy, Degraded, Unhealthy }

public class HealthMonitorService : BackgroundService
{
    // Poll workers every 5s
    // Track consecutive failures per worker
    // Apply state transitions:
    //   Healthy -> Degraded (1 failure)
    //   Degraded -> Unhealthy (2 more failures, total 3)
    //   Unhealthy -> Degraded (after 15s + 1 success)
    //   Degraded -> Healthy (after 2 successes)
}
```

---

### 5. Priority-Based Task Scheduling Algorithm

**Decision**: Implement a two-tier scheduling algorithm: (1) priority-based worker selection, (2) capability-aware fallback for high-priority tasks.

**Rationale**:
- **Priority tiers**: High tasks always check fast workers first, Medium/Low use round-robin among all healthy workers
- **Capability mapping**: Stage 2 workers tagged with `WorkerCapability` enum (Fast, Medium, Slow)
- **Fallback logic**: If all fast workers busy, high-priority task cascades to medium, then slow workers
- **O(1) lookups**: Use `Dictionary<WorkerCapability, List<WorkerInfo>>` for constant-time capability filtering
- Avoids complex priority queue algorithms (heap, red-black tree) that add unnecessary complexity

**Alternatives Considered**:
- **Priority queue (heap)**: Overkill for 4 processors, adds O(log n) overhead, harder to implement capability-aware routing
- **Weighted round-robin**: Doesn't respect strict priority for high tasks, complex weight tuning
- **Work-stealing queues**: Over-engineered for demo, intended for CPU-bound parallel tasks, not I/O orchestration
- **Least-connections routing**: Doesn't account for worker capability differences (fast vs slow)

**Implementation Notes**:
```csharp
public async Task<WorkerInfo> SelectWorkerForTask(PipelineTask task)
{
    if (task.Priority == TaskPriority.High)
    {
        // Try fast workers first
        WorkerInfo? worker = GetIdleWorker(WorkerCapability.Fast);
        if (worker != null) return worker;
        
        // Fall back to medium, then slow
        worker = GetIdleWorker(WorkerCapability.Medium) 
              ?? GetIdleWorker(WorkerCapability.Slow);
        if (worker != null) return worker;
    }
    
    // Medium/Low: round-robin across all healthy idle workers
    return GetNextIdleWorkerRoundRobin();
}
```

---

### 6. Backpressure Mechanism for Queue Overflow

**Decision**: Implement reactive backpressure where generators observe Stage 2 input queue depth and adjust generation rate dynamically.

**Rationale**:
- **Observer pattern**: Generators poll `Channel<T>.Reader.Count` or maintain shared `AtomicInteger` counter
- **Threshold-based**: When Stage 2 queue > 20 tasks, generators increase delay between task creation (e.g., 2s → 5s)
- **Hysteresis**: Resume normal rate when queue < 15 tasks (prevents oscillation)
- **Simple implementation**: No complex flow control protocols, just periodic checks and rate adjustment

**Alternatives Considered**:
- **Bounded channels with blocking**: Writers block when channel full - rejected because it freezes generator workers entirely, no graceful degradation
- **Token bucket rate limiting**: Over-engineered for demo, requires token refresh logic
- **Reactive Extensions (Rx)**: External dependency, steep learning curve for simple rate adjustment
- **Backpressure via exceptions**: Channel throws when full - poor error handling pattern, disrupts worker flow

**Implementation Notes**:
```csharp
public class GeneratorWorker : BackgroundService
{
    private int _currentDelay = 2000; // ms between tasks
    
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            // Check backpressure
            int queueDepth = _orchestrator.GetStage2QueueDepth();
            _currentDelay = queueDepth > 20 ? 5000 : 2000;
            
            PipelineTask task = GenerateTask();
            await _stage1Output.Writer.WriteAsync(task, ct);
            await Task.Delay(_currentDelay, ct);
        }
    }
}
```

---

### 7. In-Memory State Management for Metrics and Events

**Decision**: Use `ConcurrentDictionary<WorkerId, WorkerMetrics>` for worker state and `ConcurrentQueue<PipelineEvent>` with fixed-size sliding window for event history.

**Rationale**:
- **ConcurrentDictionary**: Thread-safe, O(1) lookups, built-in atomic update operations (`AddOrUpdate`, `GetOrAdd`)
- **Event history**: Queue with max capacity (30 events), dequeue oldest when adding new (FIFO sliding window)
- **No persistence**: Events and metrics cleared on restart (acceptable for demo per Article I)
- **Lock-free**: All collections use lock-free algorithms internally for high concurrency

**Alternatives Considered**:
- **IMemoryCache**: Designed for caching with expiration, not for structured state management
- **Immutable collections**: Unnecessary overhead for frequently updated metrics, creates GC pressure
- **Thread-local storage**: Doesn't support cross-thread visibility needed for orchestrator
- **Manual locks with List<T>**: Error-prone, slower than lock-free collections

**Implementation Notes**:
```csharp
// Worker metrics storage
private readonly ConcurrentDictionary<string, WorkerMetrics> _workerMetrics = new();

// Event history with sliding window
private readonly ConcurrentQueue<PipelineEvent> _recentEvents = new();
private const int MaxEvents = 30;

public void AddEvent(PipelineEvent evt)
{
    _recentEvents.Enqueue(evt);
    while (_recentEvents.Count > MaxEvents)
    {
        _recentEvents.TryDequeue(out _); // Remove oldest
    }
}
```

---

### 8. Prime Number Computation for Task Processing

**Decision**: Use simple trial division algorithm with configurable range sizes to simulate different processing durations.

**Rationale**:
- **Trial division**: Simple, predictable O(√n) complexity, sufficient for demo computational load
- **Range-based**: Tasks specify range (e.g., 1-10000), worker finds all primes in range
- **Duration control**: Larger ranges = longer processing time (supports fast/medium/slow workers)
- **No optimization needed**: Sieve of Eratosthenes or wheel factorization unnecessary for demo

**Alternatives Considered**:
- **Sieve of Eratosthenes**: More efficient (O(n log log n)), but complexity doesn't add demo value
- **CPU-intensive busy-wait**: Just `Thread.Sleep()` - rejected because it doesn't demonstrate real computation
- **External computation API**: Violates Article I (no external dependencies)
- **Parallel.For within task**: Confuses demo narrative (worker parallelism vs task parallelism)

**Implementation Notes**:
```csharp
public class PrimeCalculator
{
    public List<int> FindPrimesInRange(int start, int end)
    {
        List<int> primes = new();
        for (int n = start; n <= end; n++)
        {
            if (IsPrime(n)) primes.Add(n);
        }
        return primes;
    }
    
    private bool IsPrime(int n)
    {
        if (n < 2) return false;
        for (int i = 2; i <= Math.Sqrt(n); i++)
            if (n % i == 0) return false;
        return true;
    }
}

// Task configuration
Fast worker: range 1-5000 (2-3s processing)
Medium worker: range 1-15000 (4-6s processing)
Slow worker: range 1-30000 (7-10s processing)
```

---

### 9. Blazor Component State Management and Rendering

**Decision**: Use `StateHasChanged()` triggered by SignalR callbacks to re-render components when pipeline state updates arrive.

**Rationale**:
- **SignalR Hub**: JavaScript client calls Blazor interop method on message receipt
- **Component state**: Store `PipelineStateSnapshot` as component field, update on SignalR callback
- **StateHasChanged()**: Notifies Blazor to re-render component with new state
- **Automatic batching**: Blazor batches multiple `StateHasChanged()` calls within 2s interval for efficiency

**Alternatives Considered**:
- **Observable pattern with Rx**: Adds complexity, requires understanding Rx operators
- **EventCallback<T>**: Requires parent-child component hierarchy, doesn't work for SignalR hub broadcasts
- **CascadingParameter**: Only works for component trees, not for external SignalR updates
- **Manual DOM manipulation with JSInterop**: Bypasses Blazor, error-prone, loses reactivity

**Implementation Notes**:
```csharp
@code {
    private PipelineStateSnapshot? _currentState;
    
    protected override async Task OnInitializedAsync()
    {
        // Connect to SignalR hub
        await _hubConnection.StartAsync();
        
        // Register callback
        _hubConnection.On<PipelineStateSnapshot>("ReceivePipelineState", state =>
        {
            InvokeAsync(() =>
            {
                _currentState = state;
                StateHasChanged(); // Re-render component
            });
        });
    }
}
```

---

### 10. Configuration Management and Demo Tunability

**Decision**: Use `appsettings.json` with `IOptions<PipelineConfig>` pattern for all configurable parameters, supporting hot-reload in Development mode.

**Rationale**:
- **IOptions<T>**: .NET's standard configuration pattern, supports validation, change notifications
- **appsettings.json**: Human-readable, easy to edit, supports environment-specific overrides (Development, Production)
- **Hot-reload**: Development mode watches appsettings.json changes and reloads config without restart (useful for demo tuning)
- **Strongly-typed**: Configuration class provides IntelliSense and compile-time checks

**Alternatives Considered**:
- **Environment variables**: Harder to manage many parameters, no file-based editing
- **Command-line arguments**: Lost on restart, not persistent
- **Database configuration**: Violates Article I (no external dependencies)
- **appsettings.json without IOptions**: Requires manual `IConfiguration` parsing, no change tracking

**Implementation Notes**:
```csharp
public class PipelineConfig
{
    public int Stage1WorkerCount { get; set; } = 2;
    public int Stage2WorkerCount { get; set; } = 4;
    public int Stage3WorkerCount { get; set; } = 2;
    public int TaskGenerationIntervalMs { get; set; } = 2000;
    public int HealthCheckIntervalMs { get; set; } = 5000;
    public int MaxMissedHeartbeats { get; set; } = 3;
    public int BackpressureThreshold { get; set; } = 3;  // Low for demo visibility
    public int BackpressureResumeThreshold { get; set; } = 2; // Low for demo visibility
    public double WorkerFailureProbability { get; set; } = 0.10; // 10%
    public int WorkerRecoveryDelayMs { get; set; } = 17500; // 15-20s average
}

// Registration
builder.Services.Configure<PipelineConfig>(
    builder.Configuration.GetSection("Pipeline"));
```

---

## Summary of Key Decisions

| Area | Technology/Pattern | Rationale |
|------|-------------------|-----------|
| **Queues** | Channel<T> + ConcurrentQueue<T> | Lock-free, async-friendly, built-in backpressure |
| **Real-Time UI** | SignalR strongly-typed Hub | Compile-time safety, automatic reconnection, efficient broadcasting |
| **Workers** | BackgroundService | Built-in lifecycle, DI integration, graceful shutdown |
| **Health Monitoring** | Centralized HealthMonitorService | Single source of truth, clear state machine |
| **Scheduling** | Priority + Capability-aware | O(1) lookups, simple fallback logic |
| **Backpressure** | Reactive threshold-based | Simple polling, no blocking, graceful degradation |
| **State Management** | ConcurrentDictionary/Queue | Thread-safe, lock-free, high performance |
| **Task Computation** | Prime number trial division | Simple, predictable, configurable duration |
| **Blazor Updates** | StateHasChanged() on SignalR | Standard pattern, automatic batching |
| **Configuration** | IOptions<PipelineConfig> | Strongly-typed, hot-reload, environment-specific |

---

## Constitution Alignment Verification

All decisions align with constitutional principles:

- ✅ **Article I**: Single process, in-memory, minimal dependencies (.NET standard library only)
- ✅ **Article II**: SignalR provides real-time visibility with 2s updates
- ✅ **Article III**: Health monitoring, auto-recovery, backpressure demonstrate resilience
- ✅ **Article IV**: Priority + capability scheduling demonstrates intelligent routing
- ✅ **Article V**: Clear patterns (BackgroundService, IOptions), structured folders
- ✅ **Article VI**: Controlled throughput (3-5 tasks/10s), responsive UI
- ✅ **Article VII**: All parameters in appsettings.json, sensible defaults
- ✅ **Article VIII**: ILogger<T>, try-catch in workers, graceful degradation
- ✅ **Article IX**: xUnit tests planned for all services
- ✅ **Article X**: Documentation artifacts to be created in Phase 1

---

**Research Phase Complete** ✅  
Ready to proceed to Phase 1: Design & Contracts
