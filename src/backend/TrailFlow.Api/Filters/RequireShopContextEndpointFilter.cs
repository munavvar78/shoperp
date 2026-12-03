using TrailFlow.Application.Common.Interfaces;

namespace TrailFlow.Api.Filters;

public sealed class RequireShopContextEndpointFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var tenantService = context.HttpContext.RequestServices.GetRequiredService<ICurrentTenantService>();
        if (!tenantService.HasShopContext)
        {
            return Results.Json(
                new { error = "Active shop context is required for this operation." },
                statusCode: StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}

