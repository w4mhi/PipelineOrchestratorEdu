using FluentAssertions;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Tests.Unit.Models;

/// <summary>
/// Unit tests for the WorkerInfo model.
/// </summary>
public class WorkerInfoTests
{
    [Fact]
    public void NewWorker_ShouldHaveDefaultHealthyStatus()
    {
        // Arrange & Act
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "Worker-1",
            StageId = StageId.Stage1,
            CapabilityLevel = WorkerCapability.Fast
        };

        // Assert
        worker.HealthStatus.Should().NotBeNull();
        worker.HealthStatus.State.Should().Be(HealthState.Healthy);
    }

    [Fact]
    public void Worker_IsIdle_ShouldBeTrueWhenNoCurrentTask()
    {
        // Arrange
        WorkerInfo worker = new WorkerInfo { CurrentTask = null };

        // Assert
        worker.IsIdle.Should().BeTrue();
        worker.IsBusy.Should().BeFalse();
    }

    [Fact]
    public void Worker_IsBusy_ShouldBeTrueWhenHasCurrentTask()
    {
        // Arrange
        WorkerInfo worker = new WorkerInfo
        {
            CurrentTask = new PipelineTask()
        };

        // Assert
        worker.IsBusy.Should().BeTrue();
        worker.IsIdle.Should().BeFalse();
    }

    [Fact]
    public void Worker_ErrorRate_ShouldBeZeroWhenNoErrors()
    {
        // Arrange
        WorkerInfo worker = new WorkerInfo
        {
            TasksCompletedCount = 100,
            TotalErrorCount = 0
        };

        // Assert
        worker.ErrorRate.Should().Be(0);
    }

    [Fact]
    public void Worker_ErrorRate_ShouldCalculateCorrectly()
    {
        // Arrange
        WorkerInfo worker = new WorkerInfo
        {
            TasksCompletedCount = 90,
            TotalErrorCount = 10
        };

        // Assert
        worker.ErrorRate.Should().BeApproximately(0.1, 0.001); // 10 / 100 = 0.1
    }

    [Fact]
    public void Worker_ErrorRate_ShouldHandleZeroOperations()
    {
        // Arrange - no operations at all
        WorkerInfo worker = new WorkerInfo
        {
            TasksCompletedCount = 0,
            TotalErrorCount = 0
        };

        // Assert - should not throw, should return 0
        worker.ErrorRate.Should().Be(0);
    }

    [Theory]
    [InlineData(WorkerCapability.Fast)]
    [InlineData(WorkerCapability.Medium)]
    [InlineData(WorkerCapability.Slow)]
    public void Worker_ShouldSupportAllCapabilityLevels(WorkerCapability capability)
    {
        // Arrange & Act
        WorkerInfo worker = new WorkerInfo { CapabilityLevel = capability };

        // Assert
        worker.CapabilityLevel.Should().Be(capability);
    }

    [Fact]
    public void Worker_LastHeartbeatAt_ShouldBeSetOnCreation()
    {
        // Arrange & Act
        WorkerInfo worker = new WorkerInfo();

        // Assert
        worker.LastHeartbeatAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Worker_RegisteredAt_ShouldBeSetOnCreation()
    {
        // Arrange & Act
        WorkerInfo worker = new WorkerInfo();

        // Assert
        worker.RegisteredAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Worker_TasksCompletedCount_ShouldIncrementCorrectly()
    {
        // Arrange
        WorkerInfo worker = new WorkerInfo { TasksCompletedCount = 0 };

        // Act
        worker.TasksCompletedCount++;
        worker.TasksCompletedCount++;
        worker.TasksCompletedCount++;

        // Assert
        worker.TasksCompletedCount.Should().Be(3);
    }
}
