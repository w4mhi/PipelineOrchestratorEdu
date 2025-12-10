# API Contracts: Intelligent Pipeline Orchestrator

**Feature**: 001-pipeline-orchestrator  
**Phase**: 1 (Design & Contracts)  
**Date**: December 9, 2025

## Overview

This document defines the HTTP REST API and SignalR Hub contracts for the Intelligent Pipeline Orchestrator. The API is minimal (single endpoint for manual task injection) as the primary interface is the real-time Blazor dashboard.

---

## REST API Endpoints

### Base URL
```
http://localhost:5176/api
```

---

### POST /api/tasks

**Purpose**: Manually inject a task into the pipeline for demo purposes.

**Request**:
```json
{
  "priority": "High",
  "computationalRange": {
    "start": 1,
    "end": 10000
  }
}
```

**Request Schema**:
```typescript
{
  priority: "High" | "Medium" | "Low"  // Required
  computationalRange: {                 // Required
    start: number,                      // Min: 1, Max: 1000000
    end: number                         // Min: start, Max: 1000000
  }
}
```

**Response** (201 Created):
```json
{
  "taskId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "priority": "High",
  "computationalRange": {
    "start": 1,
    "end": 10000
  },
  "status": "Pending",
  "createdAt": "2025-12-09T10:30:00Z"
}
```

**Response Schema**:
```typescript
{
  taskId: string,          // GUID format
  priority: string,        // "High" | "Medium" | "Low"
  computationalRange: {
    start: number,
    end: number
  },
  status: "Pending",       // Always "Pending" for new tasks
  createdAt: string        // ISO 8601 datetime
}
```

**Error Responses**:

**400 Bad Request** (Invalid input):
```json
{
  "error": "ValidationError",
  "message": "computationalRange.end must be greater than or equal to computationalRange.start",
  "field": "computationalRange.end"
}
```

**503 Service Unavailable** (Backpressure active):
```json
{
  "error": "BackpressureActive",
  "message": "Pipeline is currently under heavy load. Please retry in a few seconds.",
  "queueDepth": 25,
  "threshold": 20
}
```

**Usage Example**:
```bash
curl -X POST http://localhost:5176/api/tasks \
  -H "Content-Type: application/json" \
  -d '{
    "priority": "High",
    "computationalRange": { "start": 1, "end": 5000 }
  }'
```

---

### GET /api/health

**Purpose**: Health check endpoint for monitoring (optional).

**Response** (200 OK):
```json
{
  "status": "Healthy",
  "timestamp": "2025-12-09T10:30:00Z",
  "workers": {
    "total": 8,
    "healthy": 6,
    "degraded": 1,
    "unhealthy": 1
  },
  "throughput": {
    "tasksPerMinute": 18.5
  }
}
```

**Error Response** (503 Service Unavailable):
```json
{
  "status": "Unhealthy",
  "timestamp": "2025-12-09T10:30:00Z",
  "reason": "More than 50% of workers are unhealthy",
  "workers": {
    "total": 8,
    "healthy": 2,
    "degraded": 1,
    "unhealthy": 5
  }
}
```

---

## SignalR Hub Contracts

### Hub URL
```
ws://localhost:5176/pipelineHub
```

### Connection
```javascript
const connection = new signalR.HubConnectionBuilder()
  .withUrl("/pipelineHub")
  .withAutomaticReconnect()
  .build();

await connection.start();
```

---

### Server → Client Methods

#### ReceivePipelineState

**Purpose**: Broadcast complete pipeline state snapshot to all connected clients every 2 seconds.

**Signature**:
```csharp
Task ReceivePipelineState(PipelineStateSnapshot snapshot);
```

**Message Schema**:
```json
{
  "timestamp": "2025-12-09T10:30:15Z",
  "stages": [
    {
      "stageId": "Stage1_Generator",
      "name": "Generator",
      "workerCount": 2,
      "healthyWorkerCount": 2,
      "inputQueueDepth": 0,
      "outputQueueDepth": 3,
      "throughputPerMinute": 24.0,
      "workers": [
        {
          "workerId": "Generator-1",
          "healthState": "Healthy",
          "isIdle": false,
          "currentTaskId": "abc123",
          "currentTaskPriority": "Medium",
          "currentTaskElapsedMs": 1200,
          "tasksCompleted": 45,
          "errorRate": 0.08,
          "averageProcessingTimeMs": 2100
        }
      ]
    },
    {
      "stageId": "Stage2_Processor",
      "name": "Processor",
      "workerCount": 4,
      "healthyWorkerCount": 3,
      "inputQueueDepth": 3,
      "outputQueueDepth": 2,
      "throughputPerMinute": 18.5,
      "workers": [
        {
          "workerId": "Processor-Fast-1",
          "healthState": "Healthy",
          "isIdle": true,
          "currentTaskId": null,
          "currentTaskPriority": null,
          "currentTaskElapsedMs": null,
          "tasksCompleted": 32,
          "errorRate": 0.05,
          "averageProcessingTimeMs": 2500
        },
        {
          "workerId": "Processor-Fast-2",
          "healthState": "Degraded",
          "isIdle": false,
          "currentTaskId": "def456",
          "currentTaskPriority": "High",
          "currentTaskElapsedMs": 800,
          "tasksCompleted": 28,
          "errorRate": 0.12,
          "averageProcessingTimeMs": 2800
        }
      ]
    },
    {
      "stageId": "Stage3_Aggregator",
      "name": "Aggregator",
      "workerCount": 2,
      "healthyWorkerCount": 2,
      "inputQueueDepth": 2,
      "outputQueueDepth": 0,
      "throughputPerMinute": 18.0,
      "workers": [
        {
          "workerId": "Aggregator-1",
          "healthState": "Healthy",
          "isIdle": false,
          "currentTaskId": "ghi789",
          "currentTaskPriority": "Low",
          "currentTaskElapsedMs": 300,
          "tasksCompleted": 50,
          "errorRate": 0.02,
          "averageProcessingTimeMs": 1500
        }
      ]
    }
  ],
  "totalThroughputPerMinute": 18.0,
  "totalHealthyWorkers": 7,
  "totalUnhealthyWorkers": 1,
  "bottleneckStageId": "Stage2_Processor",
  "backpressureActive": false,
  "recentEvents": [
    {
      "eventId": "evt-001",
      "timestamp": "2025-12-09T10:30:14Z",
      "eventType": "TaskCompleted",
      "workerId": "Processor-Fast-1",
      "taskId": "xyz999",
      "description": "Task xyz999 completed by Processor-Fast-1 in 2.3s",
      "metadata": {
        "durationMs": 2300,
        "success": true
      }
    },
    {
      "eventId": "evt-002",
      "timestamp": "2025-12-09T10:30:10Z",
      "eventType": "WorkerHealthChange",
      "workerId": "Processor-Fast-2",
      "taskId": null,
      "description": "Processor-Fast-2 health changed: Healthy → Degraded",
      "metadata": {
        "oldState": "Healthy",
        "newState": "Degraded"
      }
    }
  ],
  "throughputHistory": [
    { "timestamp": "2025-12-09T10:29:15Z", "tasksCompleted": 5 },
    { "timestamp": "2025-12-09T10:29:17Z", "tasksCompleted": 6 },
    { "timestamp": "2025-12-09T10:29:19Z", "tasksCompleted": 7 }
  ]
}
```

**JavaScript Client Example**:
```javascript
connection.on("ReceivePipelineState", (snapshot) => {
  console.log(`Pipeline update at ${snapshot.timestamp}`);
  
  // Update UI with new state
  updateStageVisualization(snapshot.stages);
  updateMetricsDashboard(snapshot);
  updateRecentEvents(snapshot.recentEvents);
  updateThroughputChart(snapshot.throughputHistory);
});
```

---

### Client → Server Methods

#### GetCurrentState

**Purpose**: Request immediate state snapshot (for initial load, not periodic polling).

**Signature**:
```csharp
Task<PipelineStateSnapshot> GetCurrentState();
```

**Usage**:
```javascript
// Called once on dashboard load
const initialState = await connection.invoke("GetCurrentState");
updateUI(initialState);

// Afterward, rely on server broadcasts (ReceivePipelineState)
```

**Response**: Same schema as `ReceivePipelineState`

---

## Data Transfer Objects (DTOs)

### CreateTaskRequest
```csharp
public class CreateTaskRequest
{
    [Required]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TaskPriority Priority { get; set; }
    
    [Required]
    public ComputationalRange ComputationalRange { get; set; }
}

public class ComputationalRange
{
    [Range(1, 1000000)]
    public int Start { get; set; }
    
    [Range(1, 1000000)]
    public int End { get; set; }
}
```

### TaskResponse
```csharp
public class TaskResponse
{
    public string TaskId { get; set; }
    public TaskPriority Priority { get; set; }
    public ComputationalRange ComputationalRange { get; set; }
    public string Status { get; set; }
    public DateTime CreatedAt { get; set; }
}
```

### PipelineStateSnapshot
```csharp
public class PipelineStateSnapshot
{
    public DateTime Timestamp { get; set; }
    public List<PipelineStageSnapshot> Stages { get; set; }
    public double TotalThroughputPerMinute { get; set; }
    public int TotalHealthyWorkers { get; set; }
    public int TotalUnhealthyWorkers { get; set; }
    public string? BottleneckStageId { get; set; }
    public bool BackpressureActive { get; set; }
    public List<PipelineEvent> RecentEvents { get; set; }
    public List<ThroughputDataPoint> ThroughputHistory { get; set; }
}
```

### PipelineStageSnapshot
```csharp
public class PipelineStageSnapshot
{
    public string StageId { get; set; }
    public string Name { get; set; }
    public int WorkerCount { get; set; }
    public int HealthyWorkerCount { get; set; }
    public int InputQueueDepth { get; set; }
    public int OutputQueueDepth { get; set; }
    public double ThroughputPerMinute { get; set; }
    public List<WorkerSnapshot> Workers { get; set; }
}
```

### WorkerSnapshot
```csharp
public class WorkerSnapshot
{
    public string WorkerId { get; set; }
    public string HealthState { get; set; }
    public bool IsIdle { get; set; }
    public string? CurrentTaskId { get; set; }
    public string? CurrentTaskPriority { get; set; }
    public double? CurrentTaskElapsedMs { get; set; }
    public int TasksCompleted { get; set; }
    public double ErrorRate { get; set; }
    public double AverageProcessingTimeMs { get; set; }
}
```

### PipelineEvent
```csharp
public class PipelineEvent
{
    public string EventId { get; set; }
    public DateTime Timestamp { get; set; }
    public string EventType { get; set; }
    public string? WorkerId { get; set; }
    public string? TaskId { get; set; }
    public string Description { get; set; }
    public Dictionary<string, object> Metadata { get; set; }
}
```

### ThroughputDataPoint
```csharp
public class ThroughputDataPoint
{
    public DateTime Timestamp { get; set; }
    public int TasksCompleted { get; set; }
}
```

---

## Error Codes

| Code | Description | HTTP Status |
|------|-------------|-------------|
| `ValidationError` | Invalid request parameters | 400 |
| `BackpressureActive` | Pipeline overloaded, retry later | 503 |
| `ServiceUnavailable` | System is starting up or shutting down | 503 |

---

## Rate Limiting

**Not implemented for demo** (single-user local system).

For production:
- POST /api/tasks: 60 requests per minute per IP
- GET /api/health: 120 requests per minute per IP
- SignalR connections: 10 concurrent connections per IP

---

## Authentication & Authorization

**Not implemented for demo** (local system, no sensitive data).

For production:
- Require API key or JWT token for REST endpoints
- SignalR connection requires authentication token
- Role-based access: Admin (full access), Viewer (read-only)

---

## Versioning

**API Version**: 1.0  
**URL Pattern**: `/api/v1/tasks` (future-proofing)

For this demo, version prefix omitted (just `/api/tasks`).

---

## CORS Configuration

**Development**:
```csharp
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:5176")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials(); // Required for SignalR
    });
});
```

**Production**: Restrict origins to known dashboard URLs.

---

## Contract Testing

**Unit Tests** (in `PipelineOrchestrator.Tests/Contract/`):
- `TaskControllerContractTests.cs`: Validate request/response schemas
- `SignalRHubContractTests.cs`: Verify hub method signatures and data shapes

**Integration Tests**:
- `EndToEndApiTests.cs`: POST /api/tasks → verify task appears in pipeline
- `SignalRBroadcastTests.cs`: Connect to hub, verify ReceivePipelineState messages

---

## OpenAPI Specification with Scalar

**Interactive Documentation**:
```
http://localhost:5176/scalar/v1
```

**Scalar API Reference**: Beautiful, modern API documentation and testing interface with real-time API client.

**OpenAPI JSON**:
```
http://localhost:5176/openapi/v1.json
```

---

**Contracts Complete** ✅  
REST API and SignalR Hub fully specified with schemas, examples, and error handling.
