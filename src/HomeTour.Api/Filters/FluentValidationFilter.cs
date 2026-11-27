using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;
using AppValidationException = HomeTour.Application.Common.Exceptions.ValidationException;

namespace HomeTour.Api.Filters;

/// <summary>
/// Validates action arguments with the registered IValidator of T and throws ValidationException (1001)
/// with camelCase field keys. A custom filter was chosen over SharpGrip to avoid an extra dependency.
/// </summary>
public class FluentValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, List<string>>();
        foreach (var arg in context.ActionArguments.Values)
        {
            if (arg is null) continue;
            var validatorType = typeof(IValidator<>).MakeGenericType(arg.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(
                new ValidationContext<object>(arg), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                var key = ToCamelPath(failure.PropertyName);
                if (!errors.TryGetValue(key, out var list)) errors[key] = list = [];
                list.Add(failure.ErrorMessage);
            }
        }

        if (errors.Count > 0)
            throw new AppValidationException(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));

        await next();
    }

    // "Items[0].Name" -> "items[0].name"
    private static string ToCamelPath(string path) =>
        string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
