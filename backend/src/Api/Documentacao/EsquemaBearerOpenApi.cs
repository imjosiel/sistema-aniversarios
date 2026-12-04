using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Aniversarios.Api.Documentacao;

/// <summary>
/// Registra o esquema Bearer no OpenAPI (Scalar ganha botão Authorize). Segurança
/// fica no DOCUMENTO (todas as operações por padrão); /auth/login sobrescreve com
/// lista vazia = operação anônima (§9.2 — diferencial JWT).
/// </summary>
public sealed class EsquemaBearerOpenApi : IOpenApiDocumentTransformer
{
    public Task TransformAsync(
        OpenApiDocument documento,
        OpenApiDocumentTransformerContext contexto,
        CancellationToken cancellationToken)
    {
        documento.Components ??= new OpenApiComponents();
        documento.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        documento.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Faça login em POST /api/v1/auth/login e informe o token retornado.",
        };

        documento.Security = [new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer")] = [],
        }];

        if (documento.Paths?.TryGetValue("/api/v1/auth/login", out var login) == true
            && login.Operations is not null)
        {
            foreach (var operacao in login.Operations.Values)
                operacao.Security = [];
        }

        return Task.CompletedTask;
    }
}
