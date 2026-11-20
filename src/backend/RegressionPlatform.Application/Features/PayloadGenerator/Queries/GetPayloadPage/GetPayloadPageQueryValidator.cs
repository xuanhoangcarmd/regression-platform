using FluentValidation;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GetPayloadPage;

public sealed class GetPayloadPageQueryValidator : AbstractValidator<GetPayloadPageQuery>
{
    public GetPayloadPageQueryValidator()
    {
        RuleFor(x => x.PayloadId).NotEmpty().MaximumLength(64);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1_000, PayloadPaging.MaxPageSize);
    }
}
