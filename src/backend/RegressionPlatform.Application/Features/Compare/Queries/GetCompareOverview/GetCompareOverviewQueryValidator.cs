using FluentValidation;

namespace RegressionPlatform.Application.Features.Compare.Queries.GetCompareOverview;

public sealed class GetCompareOverviewQueryValidator : AbstractValidator<GetCompareOverviewQuery>
{
    public GetCompareOverviewQueryValidator()
    {
        RuleFor(x => x.CompareId).GreaterThan(0);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
