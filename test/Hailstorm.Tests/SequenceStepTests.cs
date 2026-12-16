namespace Hailstorm.Tests;

public sealed class SequenceStepTests
{
    private sealed class CreateCardStep : ISequenceStep<TestState>
    {
        public Task ExecuteAsync(ScenarioContext<TestState> context) => Task.CompletedTask;
    }

    private sealed class Login : ISequenceStep<TestState>
    {
        public Task ExecuteAsync(ScenarioContext<TestState> context) => Task.CompletedTask;
    }

    [Fact]
    public void Name_TypeWithStepSuffix_RemovesSuffix()
    {
        ISequenceStep<TestState> step = new CreateCardStep();

        Assert.Equal("CreateCard", step.Name);
    }

    [Fact]
    public void Order_NotSet_IsZero()
    {
        ISequenceStep<TestState> step = new CreateCardStep();

        Assert.Equal(0, step.Order);
    }

    [Fact]
    public void Name_TypeWithoutSuffix_ReturnsTypeName()
    {
        ISequenceStep<TestState> step = new Login();

        Assert.Equal("Login", step.Name);
    }
}
