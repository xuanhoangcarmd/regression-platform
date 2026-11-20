using System.Text.Json;
using FluentValidation;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GeneratePayload;

public sealed class GeneratePayloadQueryValidator : AbstractValidator<GeneratePayloadQuery>
{
    public GeneratePayloadQueryValidator()
    {
        RuleFor(x => x.Request)
            .Must(request => request.ValueKind == JsonValueKind.Object)
            .WithMessage("Request must be a JSON object (GenerateRawPayloadRequest fields, e.g. { \"Vin\": \"...\" }).");
        RuleFor(x => x.PageSize).InclusiveBetween(1_000, PayloadPaging.MaxPageSize);
    }
}
