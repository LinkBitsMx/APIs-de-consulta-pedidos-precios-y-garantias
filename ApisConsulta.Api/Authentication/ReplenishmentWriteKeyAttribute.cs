using System.Security.Cryptography;
using System.Text;
using ApisConsulta.Application.ReplenishmentIntake;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ApisConsulta.Api.Authentication;

/// <summary>
/// Write access for the replenishment intake. It uses its own key
/// (<c>ReplenishmentApi:WriteKey</c>), never the read key. With
/// <c>ReplenishmentApi:Enabled</c> off or without a key configured, the routes answer
/// 404: that keeps them closed in production until they are switched on on purpose.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class ReplenishmentWriteKeyAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var enabled = configuration.GetValue<bool>("ReplenishmentApi:Enabled");
        var writeKey = configuration["ReplenishmentApi:WriteKey"];

        if (!enabled || string.IsNullOrWhiteSpace(writeKey))
        {
            context.Result = new NotFoundResult();
            return;
        }

        var sent = context.HttpContext.Request.Headers["X-API-Key"].FirstOrDefault();
        if (string.IsNullOrEmpty(sent) ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(writeKey)))
        {
            context.Result = new ObjectResult(new IntakeResponse
            {
                Code = IntakeCodes.InvalidKey,
                Message = "Missing or invalid X-API-Key (write key)."
            })
            { StatusCode = StatusCodes.Status401Unauthorized };
            return;
        }

        await next();
    }
}
