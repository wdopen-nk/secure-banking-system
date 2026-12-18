using Microsoft.AspNetCore.Antiforgery;

namespace SecureBanking.Web.Auth;

internal static class AntiforgeryFilter
{
    public static async ValueTask<object?> ValidateAsync(
        EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var context = invocation.HttpContext;
        var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();

        if (!await antiforgery.IsRequestValidAsync(context))
        {
            return Results.Problem(
                title: "The form session expired. Please try again.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        return await next(invocation);
    }
}
