# Intelligent Pipeline Orchestrator

> 🎓 **Educational Project** - This application is designed for learning about queues, backpressure, pipeline orchestration, real-time monitoring, and concurrent system design patterns.

A real-time multi-stage data processing pipeline demonstrating queue management, backpressure mechanisms, health monitoring, priority-based task scheduling, and automatic load balancing. Built with .NET 9, Blazor Server, and SignalR.

---

## 📚 What You'll Learn

This project is an educational tool for understanding:

### Queue Fundamentals
- **Inter-stage queues**: How tasks flow between pipeline stages using bounded channels
- **Queue depth monitoring**: Real-time tracking of pending tasks per queue
- **Thread-safe operations**: Using `System.Threading.Channels` for concurrent access
- **Bounded vs unbounded queues**: Understanding capacity limits and their impact

### Backpressure & Flow Control
- **What is backpressure?**: When downstream consumers can't keep up with upstream producers
- **Detection**: Monitoring queue depths to identify pressure points
- **Response mechanisms**: Slowing down task generation when queues exceed thresholds
- **Hysteresis**: Using different thresholds for activation vs deactivation to prevent oscillation

### Pipeline Orchestration
- **Multi-stage processing**: Tasks flowing through Generator → Processor → Aggregator stages
- **Worker pools**: Multiple workers per stage with different capabilities
- **Task routing**: Intelligent assignment based on priority, health, and availability
- **Load balancing**: Distributing work evenly across healthy workers

### Health Monitoring & Resilience
- **Circuit breaker pattern**: Protecting the system from cascading failures
- **Health states**: Healthy → Degraded → Unhealthy transitions
- **Automatic recovery**: Workers self-heal without manual intervention
- **Heartbeat monitoring**: Detecting failed workers via missed health checks

### Real-Time Systems
- **SignalR WebSockets**: Pushing state updates to dashboards every 2 seconds
- **Blazor Server**: Interactive UI with server-side rendering
- **Event-driven architecture**: Reacting to state changes in real-time

---

## 🏗️ Architecture Overview

```
┌─────────────────┐     ┌─────────────────┐     ┌─────────────────┐
│   STAGE 1       │     │   STAGE 2       │     │   STAGE 3       │
│   Generator     │────▶│   Processor     │────▶│   Aggregator    │
│                 │     │                 │     │                 │
│  🎲 2 workers   │     │  ⚡ 2 fast       │     │  🐢 2 workers    │
│                 │     │  🐢 3 slow      │     │                 │
└────────┬────────┘     └────────┬────────┘     └────────┬────────┘
         │                       │                       │
    Output Queue            Output Queue            Output Queue
    (capacity: 5)          (capacity: 20)          (capacity: 20)
         │                       │                       │
         ▼                       ▼                       ▼
    ┌─────────────────────────────────────────────────────────┐
    │                    SignalR Hub                          │
    │            (broadcasts every 2 seconds)                 │
    └─────────────────────────────────────────────────────────┘
                              │
                              ▼
    ┌─────────────────────────────────────────────────────────┐
    │                  Blazor Dashboard                       │
    │   • Pipeline visualization                              │
    │   • Worker health indicators (🟢🟡🔴)                   │
    │   • Queue depth monitors                                │
    │   • Throughput metrics                                  │
    │   • Bottleneck detection                                │
    └─────────────────────────────────────────────────────────┘
```

### Key Components

| Component | Purpose | Learning Concept |
|-----------|---------|------------------|
| `PipelineOrchestratorService` | Central coordinator managing stages and routing | Orchestration patterns |
| `GenericWorker` | Executes pluggable actions per stage | Strategy pattern |
| `HealthMonitorService` | Tracks worker health with circuit breaker | Resilience patterns |
| `BroadcastService` | Pushes state via SignalR | Real-time communication |
| `MetricsCollectorService` | Calculates throughput and metrics | Observability |

---

## 🚀 Quick Start (5 Minutes)

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (9.0.100 or later)
- Modern web browser (Chrome, Edge, Firefox, or Safari)

### Step 1: Clone & Build

```bash
# Clone the repository
git clone <repository-url>
cd demo

# Restore dependencies and build
dotnet restore
dotnet build
```

Expected output:
```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### Step 2: Run the Application

```bash
cd PipelineOrchestrator
dotnet run
```

Expected output:
```
info: Microsoft.Hosting.Lifetime[0]
      Now listening on: http://localhost:5176
info: PipelineOrchestrator.Workers.GenericWorker[0]
      Worker Generator-1 started
info: PipelineOrchestrator.Workers.GenericWorker[0]
      Worker Generator-2 started
...
```

### Step 3: Open Dashboard

Open your browser and navigate to: **http://localhost:5176**

You should see the pipeline dashboard with:
- Three stages (Generator → Processor → Aggregator) visualized with flow arrows
- Worker health indicators (🟢 green = healthy)
- Real-time task processing
- Throughput metrics updating every 2 seconds

### Step 4: Watch it Work!

The system will automatically:
- Generate new tasks continuously
- Assign tasks to workers based on priority
- Display worker health changes (some workers will turn 🟡 or 🔴)
- Show backpressure activating when queues fill up
- Recover workers automatically after 15-20 seconds

### Access Points

| URL | Description |
|-----|-------------|
| http://localhost:5176 | Real-time dashboard |
| http://localhost:5176/scalar/v1 | Interactive API documentation |
| http://localhost:5176/api/pipeline/ready | Pre-demo health check |
| http://localhost:5176/api/pipeline/reset | Reset pipeline state |

---

## 🎯 Educational Experiments

Try these experiments to understand the concepts:

### Experiment 1: Observe Backpressure

1. Open the dashboard at http://localhost:5176
2. Watch Stage 2's queue depth increase
3. When it exceeds the threshold (3 tasks), notice generators slow down
4. Observe the bottleneck warning indicator activate

**What you're learning**: How systems protect themselves from being overwhelmed

### Experiment 2: Worker Failure and Recovery

1. Watch workers transition through health states (🟢→🟡→🔴)
2. Notice unhealthy workers stop receiving new tasks
3. After 15-20 seconds, watch automatic recovery (🔴→🟡→🟢)
4. See load rebalancing as recovered workers rejoin the pool

**What you're learning**: Circuit breaker pattern and self-healing systems

### Experiment 3: Queue Depth Analysis

1. Monitor the queue depth displays for each stage
2. Identify which stage has the highest queue depth (bottleneck)
3. Compare input vs output queue depths for Stage 2
4. Notice color changes: green (<60%), yellow (60-89%), red (≥90%)

**What you're learning**: Bottleneck detection and capacity planning

### Experiment 4: Throughput Comparison

1. Watch the tasks/minute metric for each stage
2. Compare Stage 1 generation rate vs Stage 2 processing rate
3. Notice how backpressure maintains balance between stages

**What you're learning**: Flow matching and sustainable throughput

### Experiment 5: Manual Task Injection

```bash
# Inject a high-priority task
curl -X POST http://localhost:5176/api/task \
  -H "Content-Type: application/json" \
  -d '{
    "priority": "High",
    "computationalRange": { "start": 1, "end": 5000 }
  }'
```

**What you're learning**: Priority-based scheduling and queue management

---

## 📊 Understanding the Dashboard

### Pipeline Visualization
- **Stage Boxes**: Show stage name, worker count, queue depth, and throughput
- **Flow Arrows**: Indicate task flow between stages
- **Worker Grid**: Each worker shows health indicator and speed type

### Health Indicators
| Icon | State | Description |
|------|-------|-------------|
| 🟢 | **Healthy** | Worker operating normally, accepting tasks |
| 🟡 | **Degraded** | Worker experiencing issues, still accepting tasks |
| 🔴 | **Unhealthy** | Worker failed, not accepting tasks (recovers in 15-20s) |

### Worker Speed Icons
| Icon | Type | Description |
|------|------|-------------|
| 🎲 | Generator | Creates new tasks with random priorities |
| ⚡ | Fast | Processes tasks quickly (2-3s) |
| 🐢 | Slow | Processes tasks slowly (6-10s) |

### Queue Pressure Colors
| Color | Pressure | Action |
|-------|----------|--------|
| Green | <60% | Normal operation |
| Yellow | 60-89% | Warning - approaching capacity |
| Red | ≥90% | Critical - backpressure active |

---

## ⚙️ Configuration

Edit `appsettings.json` to experiment with different scenarios:

```json
{
  "Pipeline": {
    "Stages": [
      {
        "StageNumber": 1,
        "StageName": "Generator",
        "FastWorkerCount": 2,
        "TaskGenerationMinDelayMs": 100,
        "TaskGenerationMaxDelayMs": 500,
        "OutputQueueCapacity": 5
      }
    ],
    "Queue": {
      "BackpressureThreshold": 3,
      "BackpressureResumeThreshold": 2
    },
    "Health": {
      "WorkerFailureProbability": 0.25,
      "WorkerRecoveryDelayMs": 17500
    }
  }
}
```

### Key Parameters

| Parameter | Description | Default | Recommended Range |
|-----------|-------------|---------|-------------------|
| `FastWorkerCount` | Fast workers per stage | 2 | 1-5 |
| `SlowWorkerCount` | Slow workers per stage | 3 | 1-5 |
| `TaskGenerationMinDelayMs` | Min delay between tasks | 100 | 50-500 |
| `BackpressureThreshold` | Queue depth to slow generators | 3 | 3-50 |
| `BackpressureResumeThreshold` | Queue depth to resume generators | 2 | 2-40 |
| `WorkerFailureProbability` | % chance of failure | 0.25 (25%) | 0.05-0.30 |
| `WorkerRecoveryDelayMs` | Time before recovery | 17500 | 5000-30000 |

### Scenarios to Try

| Scenario | Configuration Change | What Happens |
|----------|---------------------|--------------|
| **High Load** | Decrease `TaskGenerationMinDelayMs` to 50 | More backpressure events |
| **Stable Workers** | Set `WorkerFailureProbability` to 0.05 | Fewer health transitions |
| **Aggressive Backpressure** | Set `BackpressureThreshold` to 2 | Earlier flow control |
| **Deep Queues** | Increase `OutputQueueCapacity` to 50 | More buffering before backpressure |

---

## 📁 Project Structure

```
PipelineOrchestrator/
├── Models/                    # Data entities (one class per file)
│   ├── PipelineTask.cs        # Task definition with priority
│   ├── WorkerInfo.cs          # Worker state and capabilities
│   ├── HealthStatus.cs        # Health tracking
│   ├── PipelineStage.cs       # Stage definition
│   ├── QueueMetrics.cs        # Queue depth tracking
│   ├── CircuitBreakerState.cs # Circuit breaker states
│   └── ...                    # 20+ model files
├── Services/                  # Core business logic
│   ├── PipelineOrchestratorService.cs  # Central coordinator
│   ├── HealthMonitorService.cs         # Health tracking
│   ├── BroadcastService.cs             # SignalR broadcasting
│   └── MetricsCollectorService.cs      # Throughput calculation
├── Workers/                   # Worker implementations
│   ├── GenericWorker.cs       # Pluggable worker executor
│   ├── WorkerFactory.cs       # Worker creation
│   ├── IWorkerAction.cs       # Action interface
│   ├── GenerateTaskAction.cs  # Stage 1 action
│   ├── ProcessTaskAction.cs   # Stage 2 action
│   └── AggregateResultsAction.cs  # Stage 3 action
├── Hubs/                      # SignalR real-time communication
│   ├── PipelineHub.cs         # WebSocket hub
│   └── IPipelineClient.cs     # Client interface
├── Components/                # Blazor UI
│   └── Pages/Dashboard.razor  # Main dashboard
├── Controllers/               # REST API
│   ├── PipelineController.cs  # Pipeline operations
│   └── TaskController.cs      # Task injection
└── wwwroot/                   # Static assets

PipelineOrchestrator.Tests/
├── Unit/                      # Unit tests (125 tests)
├── Integration/               # End-to-end tests (14 tests)
└── Concurrency/               # Thread-safety tests (9 tests)
```

---

## 🧪 Running Tests

```bash
# Run all tests (148 total)
dotnet test

# Run with verbose output
dotnet test --logger "console;verbosity=detailed"

# Run with coverage
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=opencover

# Run specific test category
dotnet test --filter "FullyQualifiedName~Unit"
dotnet test --filter "FullyQualifiedName~Integration"
dotnet test --filter "FullyQualifiedName~Concurrency"
```

---

## 🔧 Troubleshooting

### Port Already in Use

```bash
# Find and kill process on port 5176
lsof -ti:5176 | xargs kill -9

# Or use a different port
ASPNETCORE_URLS=http://localhost:5200 dotnet run
```

### Dashboard Not Updating

1. Check browser console (F12) for SignalR errors
2. Verify WebSocket support in your browser
3. Hard refresh: Ctrl+Shift+R (Windows) or Cmd+Shift+R (Mac)

### No Tasks Flowing

This is normal at startup. Wait 5-10 seconds for:
1. Workers to initialize
2. Generators to create first tasks
3. SignalR connection to establish

### High Error Rates

This is expected! The system simulates failures to demonstrate resilience. Workers will recover automatically. To reduce error rate:
1. Edit `appsettings.json`
2. Set `"WorkerFailureProbability": 0.05` (5% instead of 25%)
3. Restart application

### Application Won't Start

1. Verify .NET version: `dotnet --version` (must be 9.0+)
2. Clean and rebuild: `dotnet clean && dotnet build`
3. Check for port conflicts: `lsof -i :5176`

---

## ⚠️ Demo Limitations

This is an educational demonstration with intentional constraints:

### Architectural Limitations

| Limitation | Reason | Production Alternative |
|------------|--------|----------------------|
| **In-Memory Only** | Simplifies setup, focuses on patterns | Database or message queue |
| **Single Process** | No distributed complexity | Kubernetes, Service Fabric |
| **Simulated Failures** | Demonstrates resilience without infra failures | Real health probes |
| **No Authentication** | Focus on pipeline concepts | OAuth, API keys |
| **Limited Scale** | ~100 concurrent tasks | Horizontal scaling |

### Runtime Limitations

| Limitation | Details |
|------------|---------|
| **Worker count fixed at startup** | Cannot add/remove workers at runtime without restart |
| **No persistence** | Pipeline state lost on restart; use `/api/pipeline/reset` for clean restart |
| **Memory-bound** | No disk overflow for large queue backlogs |

### Demo-Specific Configuration

| Aspect | Demo Value | Production Value |
|--------|-----------|-----------------|
| **Backpressure thresholds** | 3/2 tasks | 20/15+ |
| **Failure probability** | 25% | <5% |
| **Recovery delay** | 17.5s | <5s |

---

## 📋 Pre-Demo Checklist

Before each demo, verify:

```bash
# 1. Check port availability
lsof -ti:5176 || echo "Port 5176 is available"

# 2. Build the application
dotnet build

# 3. Start the application
cd PipelineOrchestrator && dotnet run &

# 4. Wait for startup (5 seconds)
sleep 5

# 5. Verify system is ready
curl http://localhost:5176/api/pipeline/ready

# 6. Optional: Reset for clean state
curl -X POST http://localhost:5176/api/pipeline/reset
```

- [ ] Port 5176 is available
- [ ] Application builds without errors
- [ ] Dashboard loads at http://localhost:5176
- [ ] `/api/pipeline/ready` returns `ready: true`
- [ ] Workers are registering (check console logs)
- [ ] Tasks are flowing (queue depths changing)
- [ ] SignalR connection established (no console errors)

---

## 🎯 Demo Talking Points

### Backpressure Thresholds
> "The spec mentions thresholds of 20/15, but we've configured 3/2 for this demo so you can see backpressure activate quickly. In production, you'd tune these based on your actual processing capacity."

### Worker Failure Simulation
> "Workers have a 25% chance of failing each task - deliberately high to demonstrate the circuit breaker pattern. In production, this would be real failures from actual processing errors."

### Memory Limitations
> "This demo stores only the last 30 events and 60 seconds of throughput history. For a 90-minute demo, this keeps memory bounded. Production systems would use persistent storage."

---

## 🎓 Learning Resources

To deepen your understanding of the concepts demonstrated:

### Queue Theory
- [System.Threading.Channels Documentation](https://docs.microsoft.com/en-us/dotnet/core/extensions/channels)
- [Producer-Consumer Pattern](https://docs.microsoft.com/en-us/dotnet/standard/parallel-programming/how-to-implement-a-producer-consumer-dataflow-pattern)

### Resilience Patterns
- [Circuit Breaker Pattern](https://docs.microsoft.com/en-us/azure/architecture/patterns/circuit-breaker)
- [Retry Pattern](https://docs.microsoft.com/en-us/azure/architecture/patterns/retry)

### Real-Time Communication
- [SignalR Documentation](https://docs.microsoft.com/en-us/aspnet/core/signalr/introduction)
- [Blazor Server](https://docs.microsoft.com/en-us/aspnet/core/blazor/)

### Distributed Systems
- [Backpressure in Reactive Systems](https://www.reactivemanifesto.org/glossary#Back-Pressure)
- [Flow Control Mechanisms](https://en.wikipedia.org/wiki/Flow_control_(data))

---

## 📖 Additional Documentation

| Document | Description |
|----------|-------------|
| [spec.md](specs/001-pipeline-orchestrator/spec.md) | Complete feature specification |
| [implementation.md](specs/001-pipeline-orchestrator/implementation.md) | Technical implementation details |
| [data-model.md](specs/001-pipeline-orchestrator/data-model.md) | Entity definitions and relationships |
| [plan.md](specs/001-pipeline-orchestrator/plan.md) | Architecture decisions |
| [research.md](specs/001-pipeline-orchestrator/research.md) | Technology research and decisions |

---

## 🤝 Contributing

This is an educational project. Feel free to:
- Experiment with configurations
- Add new worker actions
- Enhance visualizations
- Report issues or suggest improvements

---

## 📄 License

MIT License - See LICENSE file for details

---

**Built for learning** 📚 | **Explore, experiment, understand** 🔬
