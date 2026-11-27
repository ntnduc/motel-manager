using HomeTour.Api.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HomeTour.Api.Filters;

/// <summary>Wraps successful ObjectResult values in the ApiResponse envelope. File/NoContent results are untouched.</summary>
public class EnvelopeResultFilter : IResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ObjectResult result) return;
        if (result.Value is ApiResponse) return;
        if (result.StatusCode is >= 400) return;
        if (result.StatusCode == StatusCodes.Status204NoContent) return;

        context.Result = new ObjectResult(ApiResponse.Ok(result.Value))
        {
            StatusCode = result.StatusCode,
        };
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
