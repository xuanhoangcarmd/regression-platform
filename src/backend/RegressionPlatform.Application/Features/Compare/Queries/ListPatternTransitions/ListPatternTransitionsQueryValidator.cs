using FluentValidation;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListPatternTransitions;

public sealed class ListPatternTransitionsQueryValidator : AbstractValidator<ListPatternTransitionsQuery>
{
    public ListPatternTransitionsQueryValidator()
    {
        RuleFor(x => x.CompareId).GreaterThan(0);
        RuleFor(x => x.PatternId).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
