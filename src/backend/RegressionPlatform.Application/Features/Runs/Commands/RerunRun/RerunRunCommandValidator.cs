using FluentValidation;

namespace RegressionPlatform.Application.Features.Runs.Commands.RerunRun;

/// <summary>Same rules as editing a run, applied only when new settings are sent.</summary>
public sealed class RerunRunCommandValidator : AbstractValidator<RerunRunCommand>
{
    public RerunRunCommandValidator()
    {
        RuleFor(x => x.RunId).GreaterThan(0);
        When(x => x.Settings is not null, () =>
        {
            RuleFor(x => x.Settings!.DatasetId).GreaterThan(0).WithName("DatasetId");
            RuleFor(x => x.Settings!.Title).NotEmpty().MaximumLength(300).WithName("Title");
            RuleFor(x => x.Settings!.Sprint).NotEmpty().MaximumLength(RunRules.SprintInputMaxLength).WithName("Sprint");
            RuleFor(x => x.Settings!.Language).MaximumLength(50).WithName("Language");
            RuleFor(x => x.Settings!.Environment).Must(RunRules.IsEnvironment).WithMessage(RunRules.EnvironmentMessage).WithName("Environment");
            RuleFor(x => x.Settings!.RunType).Must(RunRules.IsRunType).WithMessage(RunRules.RunTypeMessage).WithName("RunType");
            RuleFor(x => x.Settings!.RequestLimitPerApi)
                .GreaterThan(0)
                .When(x => x.Settings!.RequestLimitPerApi.HasValue)
                .WithName("RequestLimitPerApi");

            // Same parallelism guard as create/edit: each ≥ 1 and the product ≤ 100.
            RuleFor(x => x.Settings!.MaxParallelApis).InclusiveBetween(1, 100).WithName("MaxParallelApis");
            RuleFor(x => x.Settings!.MaxParallelRequestsPerApi).InclusiveBetween(1, 100).WithName("MaxParallelRequestsPerApi");
            RuleFor(x => x.Settings!)
                .Must(s => s.MaxParallelApis * s.MaxParallelRequestsPerApi <= 100)
                .WithMessage("Max parallel APIs × max parallel requests per API must not exceed 100.")
                .WithName("MaxParallel");
        });
    }
}
