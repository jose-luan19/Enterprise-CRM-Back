using Application.Behaviors;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace UnitTests.Application.Behaviors;

public sealed class ValidationBehaviorTests
{
    private sealed record TestRequest(string Value);

    private sealed class TestRequestValidator : AbstractValidator<TestRequest>
    {
        public TestRequestValidator()
        {
            RuleFor(request => request.Value).NotEmpty();
        }
    }

    [Fact]
    public async Task Handle_WithoutValidators_ContinuesPipeline()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([]);
        var nextCalled = false;

        var result = await behavior.Handle(
            new TestRequest("value"),
            () => { nextCalled = true; return Task.FromResult("continued"); },
            TestContext.Current.CancellationToken);

        Assert.True(nextCalled);
        Assert.Equal("continued", result);
    }

    [Fact]
    public async Task Handle_WithValidRequest_ContinuesPipeline()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([new TestRequestValidator()]);

        var result = await behavior.Handle(
            new TestRequest("value"),
            () => Task.FromResult("continued"),
            TestContext.Current.CancellationToken);

        Assert.Equal("continued", result);
    }

    [Fact]
    public async Task Handle_WithInvalidRequest_ThrowsValidationExceptionAndStopsPipeline()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([new TestRequestValidator()]);
        var nextCalled = false;

        var exception = await Assert.ThrowsAsync<ValidationException>(() => behavior.Handle(
            new TestRequest(""),
            () => { nextCalled = true; return Task.FromResult("continued"); },
            TestContext.Current.CancellationToken));

        Assert.False(nextCalled);
        Assert.Contains(exception.Errors, error => error.PropertyName == "Value");
    }
}
