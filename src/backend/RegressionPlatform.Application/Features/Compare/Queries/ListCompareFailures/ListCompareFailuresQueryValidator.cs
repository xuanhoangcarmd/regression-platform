using FluentValidation;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListCompareFailures;

public sealed class ListCompareFailuresQueryValidator : AbstractValidator<ListCompareFailuresQuery>
{
    public ListCompareFailuresQueryValidator()
    {
        RuleFor(x => x.CompareId).GreaterThan(0);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
