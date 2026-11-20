using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Review;

/// <summary>Re-types a failed result, keeping its status (NotFound, Conflict, …) and errors.</summary>
public static class ReviewResults
{
    public static Result<T> Forward<T>(Result failure) =>
        failure.Status switch
        {
            ResultStatus.NotFound => Result<T>.NotFound([.. failure.Errors]),
            ResultStatus.Conflict => Result<T>.Conflict([.. failure.Errors]),
            ResultStatus.ValidationFailure => Result<T>.ValidationFailure(failure.Errors),
            ResultStatus.Unauthorized => Result<T>.Unauthorized([.. failure.Errors]),
            ResultStatus.Forbidden => Result<T>.Forbidden([.. failure.Errors]),
            _ => Result<T>.Failure([.. failure.Errors]),
        };
}
