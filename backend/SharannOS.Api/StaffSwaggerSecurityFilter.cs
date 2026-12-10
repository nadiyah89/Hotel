using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SharannOS.Api;

// The document has a staff Bearer default; anonymous and future customer endpoints override it.
public sealed class StaffSwaggerSecurityFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        var name = metadata.OfType<IEndpointNameMetadata>().LastOrDefault()?.EndpointName;
        if (name is not null && EndpointPermissions.Staff.TryGetValue(name, out var staffPermission))
            operation.Description = $"{operation.Description}\n\nRequires staff permission `{staffPermission}` and resource scope.";
        if (name is not null && EndpointPermissions.Customer.TryGetValue(name, out var customerPermission))
            operation.Description = $"{operation.Description}\n\nRequires Firebase customer permission `{customerPermission}` and record ownership.";
        if (metadata.Any(x => x is IAllowAnonymous) ||
            !metadata.OfType<IAuthorizeData>().Any(x => x.Policy == "StaffOnly"))
            operation.Security = [];
    }
}
