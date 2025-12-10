using FluentAssertions;
using PipelineOrchestrator.Models;
using TaskStatus = PipelineOrchestrator.Models.TaskStatus;

namespace PipelineOrchestrator.Tests.Unit.Models;

/// <summary>
/// Unit tests for the PipelineTask model.
/// </summary>
public class PipelineTaskTests
{
    [Fact]
    public void NewTask_ShouldHaveUniqueTaskId()
    {
        // Arrange & Act
        PipelineTask task1 = new PipelineTask();
        PipelineTask task2 = new PipelineTask();

        // Assert
        task1.TaskId.Should().NotBeNullOrEmpty();
        task2.TaskId.Should().NotBeNullOrEmpty();
        task1.TaskId.Should().NotBe(task2.TaskId);
    }

    [Fact]
    public void NewTask_ShouldHaveDefaultValues()
    {
        // Arrange & Act
        PipelineTask task = new PipelineTask();

        // Assert
        task.Status.Should().Be(TaskStatus.Pending);
        task.RetryCount.Should().Be(0);
        task.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        task.AssignedAt.Should().BeNull();
        task.CompletedAt.Should().BeNull();
        task.AssignedWorkerId.Should().BeNull();
        task.Result.Should().BeNull();
        task.ComputationalRange.Should().NotBeNull();
    }

    [Theory]
    [InlineData(TaskPriority.High)]
    [InlineData(TaskPriority.Medium)]
    [InlineData(TaskPriority.Low)]
    public void Task_ShouldSupportAllPriorityLevels(TaskPriority priority)
    {
        // Arrange & Act
        PipelineTask task = new PipelineTask { Priority = priority };

        // Assert
        task.Priority.Should().Be(priority);
    }

    [Fact]
    public void Task_AssignedAt_ShouldBeSetWhenAssigned()
    {
        // Arrange
        PipelineTask task = new PipelineTask();
        DateTime assignedTime = DateTime.UtcNow;

        // Act
        task.AssignedAt = assignedTime;
        task.AssignedWorkerId = "Worker-1";
        task.Status = TaskStatus.Assigned;

        // Assert
        task.AssignedAt.Should().Be(assignedTime);
        task.AssignedWorkerId.Should().Be("Worker-1");
        task.Status.Should().Be(TaskStatus.Assigned);
    }

    [Fact]
    public void Task_CompletedAt_ShouldBeSetWhenCompleted()
    {
        // Arrange
        PipelineTask task = new PipelineTask
        {
            AssignedAt = DateTime.UtcNow.AddSeconds(-5)
        };
        DateTime completedTime = DateTime.UtcNow;

        // Act
        task.CompletedAt = completedTime;
        task.Status = TaskStatus.Completed;

        // Assert
        task.CompletedAt.Should().Be(completedTime);
        task.Status.Should().Be(TaskStatus.Completed);
    }

    [Fact]
    public void Task_RetryCount_ShouldIncrementOnFailure()
    {
        // Arrange
        PipelineTask task = new PipelineTask();

        // Act
        task.RetryCount++;
        task.Status = TaskStatus.Failed;

        // Assert
        task.RetryCount.Should().Be(1);
        task.Status.Should().Be(TaskStatus.Failed);
    }

    [Fact]
    public void Task_Result_ShouldStoreProcessingResults()
    {
        // Arrange
        PipelineTask task = new PipelineTask();
        TaskResult result = new TaskResult
        {
            PrimeCount = 10,
            Primes = new List<int> { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29 }
        };

        // Act
        task.Result = result;

        // Assert
        task.Result.Should().NotBeNull();
        task.Result.PrimeCount.Should().Be(10);
        task.Result.Primes.Should().HaveCount(10);
    }
}
