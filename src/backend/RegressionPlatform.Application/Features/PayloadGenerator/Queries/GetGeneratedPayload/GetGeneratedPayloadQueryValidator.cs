using FluentValidation;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GetGeneratedPayload;

public sealed class GetGeneratedPayloadQueryValidator : AbstractValidator<GetGeneratedPayloadQuery>
{
    public GetGeneratedPayloadQueryValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(64);
    }
}
