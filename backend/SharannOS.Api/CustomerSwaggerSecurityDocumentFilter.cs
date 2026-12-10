using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SharannOS.Api;

public sealed class CustomerSwaggerSecurityDocumentFilter : IDocumentFilter
{
    public void Apply(OpenApiDocument document, DocumentFilterContext context)
    {
        foreach (var path in document.Paths.Values)
        {
            if (path.Operations is null) continue;
            foreach (var operation in path.Operations.Values)
            {
                if (operation.OperationId is not string name || !EndpointPermissions.Customer.ContainsKey(name)) continue;
                operation.Security = [new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("FirebaseCustomer", document)] = []
                }];
            }
        }
    }
}
