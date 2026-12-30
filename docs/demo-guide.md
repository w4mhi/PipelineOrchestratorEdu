# Presenting the demo

Notes for showing the Pipeline Orchestrator to an audience. For what the program does,
see the [README](../README.md).

## Before you start

```bash
dotnet build
dotnet run --project PipelineOrchestrator      # in its own terminal
curl http://localhost:5176/api/pipeline/ready  # "ready": true
```

- [ ] Port 5176 is free (`lsof -ti:5176` prints nothing before you start).
- [ ] The build has no errors.
- [ ] The dashboard loads at http://localhost:5176 and shows "Connection: Connected".
- [ ] Queue depths change from one update to the next.

For a clean start between two sessions:

```bash
curl -X POST http://localhost:5176/api/pipeline/reset
```

## Talking points

**Why the first queue is always full.** The generators make several tasks a second, and
the transfer to the next stage moves two a second. The queue holds five, so it fills at
once. The settings are chosen for that: the audience sees backpressure in the first
seconds. A real system would have a far larger queue and would not be this lopsided.

**Why so many tasks fail.** One Prime task in four fails on purpose. That is far more than
a real system should see; it is high so that retries, degraded workers and the dead-letter
queue show up within a minute.

**Why busy workers turn red.** The slow Prime workers take longer on one task than the
health monitor waits for a heartbeat (15 seconds). They are reported unhealthy while they
work. It is a good opening for a discussion of what a health check should measure.

**Memory.** The program keeps the last 30 events and 60 seconds of throughput history, so
it can run through a long session without growing.

## If something goes wrong

- The dashboard stopped updating: reload the page; the connection is rebuilt.
- The pipeline is stuck in "ShuttingDown": stop the program with Ctrl+C and start it again.
