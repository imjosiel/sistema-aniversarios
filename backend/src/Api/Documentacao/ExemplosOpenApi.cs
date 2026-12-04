using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Aniversarios.Api.Documentacao;

/// <summary>Exemplos concretos usados pelo Scalar e pelo JSON do OpenAPI.</summary>
public sealed class ExemplosOpenApi : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var chave = $"{context.Description.HttpMethod} {context.Description.RelativePath}";
        switch (chave)
        {
            case "POST api/v1/usuarios":
                ExemploRequisicao(operation, """
                {
                  "nome": "Maria",
                  "sobrenome": "da Silva",
                  "email": "maria@example.com",
                  "genero": "Feminino",
                  "dataNascimento": "1998-02-28",
                  "enderecos": [{
                    "cep": "01001000",
                    "logradouro": "Praça da Sé",
                    "numero": "100",
                    "complemento": null,
                    "bairro": "Sé",
                    "cidade": "São Paulo",
                    "uf": "SP",
                    "principal": true
                  }]
                }
                """);
                ExemploResposta(operation, "201", """
                {
                  "id": 1,
                  "nome": "Maria",
                  "sobrenome": "da Silva",
                  "email": "maria@example.com",
                  "genero": "Feminino",
                  "dataNascimento": "1998-02-28",
                  "enderecos": [{
                    "id": 1,
                    "cep": "01001000",
                    "logradouro": "Praça da Sé",
                    "numero": "100",
                    "complemento": null,
                    "bairro": "Sé",
                    "cidade": "São Paulo",
                    "uf": "SP",
                    "principal": true
                  }]
                }
                """);
                break;

            case "PUT api/v1/usuarios/{id}":
                ExemploRequisicao(operation, """
                {
                  "nome": "Maria",
                  "sobrenome": "da Silva",
                  "email": "maria@example.com",
                  "genero": "Feminino",
                  "dataNascimento": "1998-02-28"
                }
                """);
                break;

            case "POST api/v1/usuarios/{usuarioId}/enderecos":
            case "PUT api/v1/usuarios/{usuarioId}/enderecos/{enderecoId}":
                ExemploRequisicao(operation, """
                {
                  "cep": "01001000",
                  "logradouro": "Praça da Sé",
                  "numero": "100",
                  "complemento": null,
                  "bairro": "Sé",
                  "cidade": "São Paulo",
                  "uf": "SP",
                  "principal": false
                }
                """);
                break;

            case "POST api/v1/rotinas/aniversariantes/execucoes":
                ExemploRequisicao(operation, """{ "dataReferencia": "2026-12-04" }""");
                ExemploResposta(operation, "202", """
                {
                  "dataReferencia": "2026-12-04",
                  "totalAniversariantes": 1,
                  "novasNotificacoes": 1,
                  "jaProcessadas": 0
                }
                """);
                break;

            case "GET api/v1/ceps/{cep}":
                ExemploResposta(operation, "200", """
                {
                  "cep": "01001000",
                  "logradouro": "Praça da Sé",
                  "bairro": "Sé",
                  "cidade": "São Paulo",
                  "uf": "SP"
                }
                """);
                break;
        }

        return Task.CompletedTask;
    }

    private static void ExemploRequisicao(OpenApiOperation operation, string json)
    {
        if (operation.RequestBody?.Content?.TryGetValue("application/json", out var conteudo) == true)
            conteudo.Example = JsonNode.Parse(json);
    }

    private static void ExemploResposta(OpenApiOperation operation, string status, string json)
    {
        if (operation.Responses?.TryGetValue(status, out var resposta) == true
            && resposta.Content?.TryGetValue("application/json", out var conteudo) == true)
            conteudo.Example = JsonNode.Parse(json);
    }
}
