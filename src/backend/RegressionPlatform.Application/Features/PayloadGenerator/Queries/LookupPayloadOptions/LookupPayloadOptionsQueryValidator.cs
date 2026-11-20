using FluentValidation;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.LookupPayloadOptions;

public sealed class LookupPayloadOptionsQueryValidator : AbstractValidator<LookupPayloadOptionsQuery>
{
    public LookupPayloadOptionsQueryValidator()
    {
        RuleFor(x => x.Kind)
            .Must(kind => PayloadReferenceLists.Kinds.Contains(kind?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Kind must be one of: {string.Join(", ", PayloadReferenceLists.Kinds)}.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
