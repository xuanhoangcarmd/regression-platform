using FluentValidation;

namespace RegressionPlatform.Application.Features.Compare.Queries.GetRequestDiffEntries;

public sealed class GetRequestDiffEntriesQueryValidator : AbstractValidator<GetRequestDiffEntriesQuery>
{
    public GetRequestDiffEntriesQueryValidator()
    {
        RuleFor(x => x.CompareId).GreaterThan(0);
        RuleFor(x => x.RequestId).GreaterThan(0);
        RuleFor(x => x.PathContains).MaximumLength(500);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
