using FluentValidation;

namespace RegressionPlatform.Application.Features.RequestPool.Queries.GetRequestInputs;

public sealed class GetRequestInputsQueryValidator : AbstractValidator<GetRequestInputsQuery>
{
    public GetRequestInputsQueryValidator()
    {
        RuleFor(x => x)
            .Must(x => (x.DatasetId is not null) ^ (x.RunId is not null))
            .WithName("Scope")
            .WithMessage("Pass exactly one of datasetId or runId.");
        RuleFor(x => x.DatasetId).GreaterThan(0).When(x => x.DatasetId is not null);
        RuleFor(x => x.RunId).GreaterThan(0).When(x => x.RunId is not null);
        RuleFor(x => x.RequestId).GreaterThan(0).When(x => x.RequestId is not null);
        RuleFor(x => x.Search).MaximumLength(300);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.MaxBodyChars).InclusiveBetween(100, 100_000);
    }
}
