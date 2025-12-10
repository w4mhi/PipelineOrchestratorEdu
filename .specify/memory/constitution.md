## Core Principles

## Software Engineering Rules
1. Use strong types, no 'var' are allowed.
2. Follow SOLID principles.
3. Ensure high cohesion and low coupling.
4. Write unit tests for all new functionality.
5. Ensure code is well-documented with XML comments.
6. Use ILogger nullable for Libraries. Use ILogger non-nullable for Applications.
7. ILogger parameter should be always the last parameter in method signatures.
8. IConfiguration should be injected via constructor and not method parameters.
9. IConfiguration should not be used directly in methods.
10. IConfiguration and IOptions<T> should not be mixed in the same class.
11. IConfiguration and IOptions should be the first parameters in constructor signatures.
12. Avoid using magic strings; use constants or enums instead.
13. Ensure proper exception handling with custom exceptions where appropriate.
14. Follow the Single Responsibility Principle for classes and methods.
15. Use meaningful names for variables, methods, and classes.
16. Ensure methods do not exceed 30 lines of code.
17. Avoid deep nesting; refactor into smaller methods if necessary.
18. Use LINQ for collections manipulation where appropriate.
19. One class per file.
20. The folder convention is Model will depends only on other models, Interface will depend only on other interfaces and models, Library can have any dependencies.
21. Keep line length under 120 characters.
22. Follow DRY (Don't Repeat Yourself) principle.
23. Use dependency injection for all services.
24. Avoid static classes except for extension methods.
25. Use async/await for all I/O operations.
26. Follow naming conventions: PascalCase for classes and methods, camelCase for variables and parameters.
27. No variables should be preceded by '_'.
28. Use 'this' always for local defined variables.
29. Always use explicit include <ImplicitUsings>disable</ImplicitUsings>
30. Initialize logger to console for development environment.
31. Do not use hard-coded values. Define them as constants.
32. All values for variables which can be changed in the code should be defined in the appsettings.json for each environment.

# Project Constitution: Intelligent Pipeline Orchestrator

**Project Name:** Intelligent Pipeline Orchestrator  
**Purpose:** A demonstration system showcasing multi-stage data processing with health monitoring, priority-based task scheduling, and intelligent load balancing across worker pools  
**Target Audience:** Software development team working with microservices architecture  
**Primary Technology Stack:** .NET 9, Blazor Server, SignalR  

**Ratification Date:** December 9, 2024  
**Last Amended Date:** December 9, 2024  
**Constitution Version:** 1.0.0  

---

## Article I: Architectural Simplicity and Clarity

### Principle
All architectural decisions must prioritize **clarity and demonstrability** over complexity. This is a demonstration system designed to teach and showcase orchestration patterns - not a production deployment.

### Rationale
The primary goal is to clearly illustrate orchestration concepts to a technical audience within a 90-minute live demo. Overly complex architectures obscure the core patterns being demonstrated and increase the risk of demo failures.

### Implementation Guidelines
1. **In-Memory First**: All data storage (queues, state, metrics) must use in-memory data structures - no external databases, message brokers, or caching layers
2. **Single Process**: The entire system runs as a single .NET process with multiple background services - no containerization or distributed deployment required
3. **Minimal Dependencies**: Only use essential NuGet packages (.NET runtime, Blazor, SignalR) - avoid third-party orchestration frameworks
4. **Self-Contained**: The system must run successfully on a developer workstation with only .NET SDK installed

### Validation Criteria
- [ ] Can the system be started with a single `dotnet run` command?
- [ ] Does the system require zero external infrastructure (databases, message queues, etc.)?
- [ ] Can the entire system architecture be explained on a single diagram?
- [ ] Are all dependencies justified and documented?

---

## Article II: Real-Time Observability

### Principle
Every orchestration decision and state change must be **immediately visible** in the Blazor UI with no manual refresh required.

### Rationale
A live demonstration requires real-time visual feedback to show the audience exactly what the orchestrator is doing at any moment. Delayed or manual updates break the narrative flow and reduce impact.

### Implementation Guidelines
1. **SignalR Hub**: Implement a central SignalR hub that broadcasts all state changes to connected clients
2. **2-Second Update Cycle**: All metrics and status updates must push to clients at maximum 2-second intervals
3. **Event-Driven Updates**: Worker state changes (health transitions, task assignments) must trigger immediate UI updates
4. **Visual Indicators**: Use color-coded status (🟢🟡🔴), progress bars, and animations to show activity
5. **Historical Context**: Maintain and display the last 60 seconds of throughput data in real-time charts

### Validation Criteria
- [ ] Do all state changes appear in the UI within 2 seconds without page refresh?
- [ ] Can an observer understand system behavior by watching the UI alone?
- [ ] Are worker health transitions visible immediately?
- [ ] Do metrics update continuously during operation?

---

## Article III: Resilience and Fault Tolerance

### Principle
The system must **demonstrate graceful degradation** through simulated failures while maintaining operational continuity.

### Rationale
Real-world orchestrators must handle worker failures, task retries, and recovery scenarios. The demo must showcase these patterns in action to teach proper microservice resilience.

### Implementation Guidelines
1. **Simulated Failures**: Workers randomly transition to unhealthy states (10-15% probability over time)
2. **Auto-Recovery**: Unhealthy workers automatically recover after 15-20 seconds
3. **Health-Aware Routing**: The orchestrator must never assign tasks to unhealthy workers
4. **Backpressure Handling**: Stage 1 generators slow down when Stage 2 queue exceeds 20 items
5. **Continuous Operation**: The system continues processing through individual worker failures

### Validation Criteria
- [ ] Does the system continue processing when workers fail?
- [ ] Are unhealthy workers excluded from task assignment?
- [ ] Do workers recover automatically without manual intervention?
- [ ] Is backpressure applied correctly when queues fill?

---

## Article IV: Intelligent Task Scheduling

### Principle
Task assignment must demonstrate **priority-based and capability-aware** scheduling that optimizes for both urgency and worker efficiency.

### Rationale
Modern orchestrators balance multiple constraints (priority, worker capability, load distribution) when assigning work. The demo must clearly show this decision-making process.

### Implementation Guidelines
1. **Three Priority Levels**: High, Medium, Low (assigned randomly by generators)
2. **Worker Capabilities**: Stage 2 processors have different speeds (fast: 2-3s, medium: 4-6s, slow: 7-10s)
3. **Priority Routing**: High-priority tasks route to fastest available healthy worker
4. **Load Balancing**: Medium/Low priority tasks distribute evenly across healthy workers
5. **Queue Visualization**: Display pending tasks organized by priority with color coding

### Validation Criteria
- [ ] Do high-priority tasks complete faster than low-priority tasks on average?
- [ ] Are faster workers assigned high-priority tasks preferentially?
- [ ] Is load distributed fairly among healthy workers?
- [ ] Can observers see the scheduling decisions in the UI?

---

## Article V: Code Quality and Maintainability

### Principle
Code must be **readable, well-structured, and maintainable** - optimized for someone seeing it for the first time in a demo context.

### Rationale
During Q&A, attendees may ask to see code implementation. Messy or overly clever code undermines credibility and makes the demo harder to understand.

### Implementation Guidelines
1. **Clear Naming**: Use descriptive names for classes, methods, and variables (e.g., `PipelineOrchestrator`, `AssignTaskToWorker`)
2. **Single Responsibility**: Each class/method has one clear purpose
3. **Minimal Abstractions**: Avoid excessive interfaces, base classes, or design patterns unless they serve a clear educational purpose
4. **Inline Documentation**: Use XML comments for public APIs and complex algorithms
5. **Structured Folders**: Organize code by concern (Services/, Models/, Hubs/, Components/)

### Validation Criteria
- [ ] Can someone unfamiliar with the code understand a class's purpose from its name and structure?
- [ ] Are complex algorithms explained with comments?
- [ ] Is the codebase organized logically?
- [ ] Can the project be built without warnings?

---

## Article VI: Performance and Responsiveness

### Principle
The system must maintain **responsive UI and realistic throughput** that demonstrates orchestration under load without overwhelming the demo environment.

### Rationale
A laggy or unresponsive demo breaks immersion and suggests poor implementation. However, excessive load may cause demo instability.

### Implementation Guidelines
1. **Controlled Throughput**: Generators create 3-5 tasks per 10 seconds (total across all generators)
2. **Responsive UI**: SignalR updates must not block the UI thread
3. **Efficient State Management**: Use concurrent collections for thread-safe state access
4. **Reasonable Load**: System handles 50-100 tasks total without performance degradation
5. **Visual Smoothness**: Animations and chart updates remain fluid (30+ fps)

### Validation Criteria
- [ ] Does the UI remain responsive during peak task processing?
- [ ] Can the system sustain configured throughput for 10+ minutes?
- [ ] Are background services properly configured to avoid thread pool starvation?
- [ ] Do real-time charts update smoothly?

---

## Article VII: Configuration and Flexibility

### Principle
Key system parameters must be **easily configurable** without code changes to adapt the demo for different scenarios.

### Rationale
Demo requirements may change based on audience, time constraints, or technical issues. Configuration flexibility enables quick adjustments without rebuilding.

### Implementation Guidelines
1. **Configuration File**: Use `appsettings.json` for tunable parameters:
   - Worker counts per stage
   - Task generation rates
   - Health check intervals
   - Failure probability rates
   - Queue size thresholds
2. **Sensible Defaults**: Default values produce a compelling demo without tuning
3. **Runtime Overrides**: Allow environment variables to override settings for quick testing
4. **Validation**: Validate configuration at startup and fail fast with clear error messages

### Validation Criteria
- [ ] Can worker counts be changed without modifying code?
- [ ] Are all timing parameters configurable?
- [ ] Does the system validate configuration and provide helpful error messages?
- [ ] Do default settings produce a good demo experience?

---

## Article VIII: Error Handling and Logging

### Principle
All errors must be **logged clearly and handled gracefully** - the system should never crash during a demo.

### Rationale
Demo environments are unpredictable. Proper error handling ensures the system continues operating even when unexpected issues occur, maintaining professionalism.

### Implementation Guidelines
1. **Structured Logging**: Use `ILogger<T>` with appropriate log levels (Information, Warning, Error)
2. **Try-Catch Boundaries**: Wrap all background service operations in try-catch blocks
3. **Graceful Degradation**: Worker failures are treated as expected behavior (transition to unhealthy)
4. **Console Output**: Key events (task assignments, worker state changes) log to console for troubleshooting
5. **No Silent Failures**: All exceptions are logged with context (worker ID, task ID, operation)

### Validation Criteria
- [ ] Does the system continue operating when individual workers throw exceptions?
- [ ] Are all errors logged with sufficient context for debugging?
- [ ] Can errors be traced to specific workers or operations?
- [ ] Is the console output useful for understanding system behavior during demos?

---

## Article IX: Testing and Validation

### Principle
Core orchestration logic must be **unit tested** to ensure correct behavior under various scenarios.

### Rationale
Live demos are high-stakes. Unit tests provide confidence that scheduling logic, health checks, and state transitions work correctly before presenting to an audience.

### Implementation Guidelines
1. **Test Coverage**: Minimum 70% code coverage for orchestration services
2. **Scenario Testing**: Test key scenarios:
   - Priority-based task assignment
   - Health-aware worker selection
   - Backpressure activation
   - Worker recovery
3. **Isolated Tests**: Use mocks/fakes to test services in isolation from SignalR and Blazor
4. **Integration Smoke Test**: One end-to-end test verifying the full pipeline processes tasks

### Validation Criteria
- [ ] Are core orchestration services covered by unit tests?
- [ ] Do tests cover priority routing, health checks, and backpressure?
- [ ] Can tests run independently in CI/CD?
- [ ] Is there at least one integration test validating end-to-end flow?

---

## Article X: Documentation and Demo Readiness

### Principle
The project must include **comprehensive documentation** enabling anyone to run the demo successfully without prior knowledge.

### Rationale
Other team members may need to run or modify the demo. Clear documentation reduces setup time and prevents demo failures due to configuration issues.

### Implementation Guidelines
1. **README.md**: Include:
   - Project purpose and architecture overview
   - Prerequisites (.NET version, OS requirements)
   - Step-by-step setup instructions
   - How to run the application
   - Configuration options
   - Troubleshooting common issues
2. **Architecture Diagram**: Visual representation of pipeline stages, workers, and data flow
3. **Code Comments**: Explain complex orchestration logic inline
4. **Demo Script**: Optional talking points for presenters

### Validation Criteria
- [ ] Can someone unfamiliar with the project run it successfully using only the README?
- [ ] Is there a visual architecture diagram?
- [ ] Are all configuration options documented?
- [ ] Is troubleshooting guidance provided?

---

## Governance and Amendment Process

### Constitutional Authority
This constitution serves as the **primary decision-making framework** for all development activities related to this project. When implementation choices are ambiguous, the constitution provides the tiebreaker.

### Amendment Process
1. **Proposal**: Any team member can propose constitutional amendments
2. **Review**: Proposed changes are reviewed against project goals (demo clarity, reliability)
3. **Approval**: Changes require consensus from project maintainer(s)
4. **Versioning**: Amendments increment the constitution version using semantic versioning:
   - **MAJOR**: Fundamental principle changes or removals
   - **MINOR**: New principles or material expansions
   - **PATCH**: Clarifications or formatting

### Conflict Resolution
When a specification, plan, or implementation conflicts with the constitution:
1. The constitution takes precedence
2. The conflicting artifact must be revised to align
3. If the constitution is determined to be wrong, it must be amended before proceeding

---

## Appendix: Decision-Making Examples

### Example 1: External Database Request
**Question**: Should we use PostgreSQL for storing task history?  
**Answer**: **No** - violates Article I (Architectural Simplicity). Use in-memory collections. Historical data can be cleared on restart.

### Example 2: Complex Scheduling Algorithm
**Question**: Should we implement weighted round-robin with fairness quotas?  
**Answer**: **No** - violates Article I (Architectural Simplicity). Use simple priority routing to fastest available healthy worker.

### Example 3: Third-Party UI Library
**Question**: Should we use a charting library like Chart.js?  
**Answer**: **Maybe** - acceptable if it improves Article II (Real-Time Observability) and doesn't add significant complexity. Evaluate trade-offs.

### Example 4: Performance Optimization
**Question**: Should we batch SignalR updates to reduce message frequency?  
**Answer**: **No** - violates Article II (Real-Time Observability). 2-second update frequency is already reasonable and maintains real-time visibility.

---

**End of Constitution**

This constitution shall govern all development activities for the Intelligent Pipeline Orchestrator demonstration project. All specifications, plans, and implementations must adhere to these principles.