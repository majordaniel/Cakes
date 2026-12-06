using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CakeShop.Api.Validation;

public sealed class FluentValidationActionFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var value in context.ActionArguments.Values.Where(value => value is not null))
        {
            var validatorType = typeof(IValidator<>).MakeGenericType(value!.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator) continue;
            var result = await validator.ValidateAsync(new ValidationContext<object>(value), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                if (!errors.TryGetValue(failure.PropertyName, out var messages)) errors[failure.PropertyName] = messages = [];
                messages.Add(failure.ErrorMessage);
            }
        }
        if (errors.Count > 0)
        {
            var problem = new ValidationProblemDetails(errors.ToDictionary(item => item.Key, item => item.Value.Distinct().ToArray())) { Title = "Validation failed." };
            context.Result = new BadRequestObjectResult(problem);
            return;
        }
        await next();
    }
}
