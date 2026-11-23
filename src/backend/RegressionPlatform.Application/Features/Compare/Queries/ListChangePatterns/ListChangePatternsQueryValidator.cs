using FluentValidation;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListChangePatterns;

public sealed class ListChangePatternsQueryValidator : AbstractValidator<ListChangePatternsQuery>
{
    public ListChangePatternsQueryValidator()
    {
        RuleFor(x => x.CompareId).GreaterThan(0);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
        RuleFor(x => x.PathContains).MaximumLength(500);
    }
}
