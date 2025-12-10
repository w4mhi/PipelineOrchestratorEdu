using FluentAssertions;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Tests.Unit.Models;

/// <summary>
/// Unit tests for the PipelineConfig model and its validation.
/// </summary>
public class PipelineConfigTests
{
    private static PipelineConfig CreateValidConfig()
    {
        return new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig
                {
                    StageNumber = 1,
                    StageName = "Generator",
                    ActionName = WorkerActionNames.Generator,
                    FastWorkerCount = 2,
                    SlowWorkerCount = 0,
                    OutputQueueCapacity = 5
                },
                new StageConfig
                {
                    StageNumber = 2,
                    StageName = "Processor",
                    ActionName = WorkerActionNames.Prime,
                    FastWorkerCount = 2,
                    SlowWorkerCount = 2,
                    OutputQueueCapacity = 20
                }
            },
            Queue = new QueueConfig(),
            Health = new HealthConfig(),
            Tasks = new TaskConfig(),
            Monitoring = new MonitoringConfig(),
            General = new GeneralConfig()
        };
    }

    [Fact]
    public void Validate_WithValidConfig_ShouldNotThrow()
    {
        // Arrange
        PipelineConfig config = CreateValidConfig();

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().NotThrow();
    }

    [Fact]
    public void Validate_WithNoStages_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>()
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*at least 2 stages*");
    }

    [Fact]
    public void Validate_WithOneStage_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig
                {
                    StageNumber = 1,
                    StageName = "Generator",
                    ActionName = WorkerActionNames.Generator,
                    FastWorkerCount = 1
                }
            }
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*at least 2 stages*");
    }

    [Fact]
    public void Validate_WithMoreThan10Stages_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = Enumerable.Range(1, 11).Select(i => new StageConfig
            {
                StageNumber = i,
                StageName = $"Stage{i}",
                ActionName = i == 1 ? WorkerActionNames.Generator : WorkerActionNames.Prime,
                FastWorkerCount = 1
            }).ToList()
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*maximum of 10 stages*");
    }

    [Fact]
    public void Validate_WithNonSequentialStageNumbers_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig { StageNumber = 1, StageName = "Generator", ActionName = WorkerActionNames.Generator, FastWorkerCount = 1 },
                new StageConfig { StageNumber = 3, StageName = "Processor", ActionName = WorkerActionNames.Prime, FastWorkerCount = 1 } // Should be 2
            }
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Stage numbers must be sequential*");
    }

    [Fact]
    public void Validate_WithInvalidActionName_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig { StageNumber = 1, StageName = "Generator", ActionName = WorkerActionNames.Generator, FastWorkerCount = 1 },
                new StageConfig { StageNumber = 2, StageName = "Processor", ActionName = "InvalidAction", FastWorkerCount = 1 }
            }
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Invalid ActionName*");
    }

    [Fact]
    public void Validate_WithEmptyActionName_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig { StageNumber = 1, StageName = "Generator", ActionName = WorkerActionNames.Generator, FastWorkerCount = 1 },
                new StageConfig { StageNumber = 2, StageName = "Processor", ActionName = "", FastWorkerCount = 1 }
            }
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*ActionName is required*");
    }

    [Fact]
    public void Validate_Stage1WithNonGeneratorAction_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig { StageNumber = 1, StageName = "Generator", ActionName = WorkerActionNames.Prime, FastWorkerCount = 1 },
                new StageConfig { StageNumber = 2, StageName = "Processor", ActionName = WorkerActionNames.Prime, FastWorkerCount = 1 }
            }
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Stage 1 must have ActionName 'Generator'*");
    }

    [Fact]
    public void Validate_WithTooManyWorkersPerStage_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig { StageNumber = 1, StageName = "Generator", ActionName = WorkerActionNames.Generator, FastWorkerCount = 1 },
                new StageConfig { StageNumber = 2, StageName = "Processor", ActionName = WorkerActionNames.Prime, FastWorkerCount = 6, SlowWorkerCount = 6 }
            }
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*exceeds maximum of 10 workers per stage*");
    }

    [Fact]
    public void Validate_WithZeroWorkers_ShouldThrow()
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig { StageNumber = 1, StageName = "Generator", ActionName = WorkerActionNames.Generator, FastWorkerCount = 1 },
                new StageConfig { StageNumber = 2, StageName = "Processor", ActionName = WorkerActionNames.Prime, FastWorkerCount = 0, SlowWorkerCount = 0 }
            }
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*At least 1 worker*is required*");
    }

    [Fact]
    public void GetStage_WithValidStageNumber_ShouldReturnStage()
    {
        // Arrange
        PipelineConfig config = CreateValidConfig();

        // Act
        StageConfig? stage = config.GetStage(1);

        // Assert
        stage.Should().NotBeNull();
        stage!.StageName.Should().Be("Generator");
    }

    [Fact]
    public void GetStage_WithInvalidStageNumber_ShouldReturnNull()
    {
        // Arrange
        PipelineConfig config = CreateValidConfig();

        // Act
        StageConfig? stage = config.GetStage(99);

        // Assert
        stage.Should().BeNull();
    }

    [Theory]
    [InlineData(WorkerActionNames.Generator)]
    [InlineData(WorkerActionNames.Prime)]
    [InlineData(WorkerActionNames.Fibonacci)]
    public void Validate_WithValidActionNames_ShouldNotThrow(string actionName)
    {
        // Arrange
        PipelineConfig config = new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig { StageNumber = 1, StageName = "Generator", ActionName = WorkerActionNames.Generator, FastWorkerCount = 1 },
                new StageConfig { StageNumber = 2, StageName = "Processor", ActionName = actionName == WorkerActionNames.Generator ? WorkerActionNames.Prime : actionName, FastWorkerCount = 1 }
            }
        };

        // Act & Assert
        Action act = () => config.Validate();
        act.Should().NotThrow();
    }
}
