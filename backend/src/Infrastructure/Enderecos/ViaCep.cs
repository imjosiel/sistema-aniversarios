using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aniversarios.Application.Enderecos;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Enderecos;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Aniversarios.Infrastructure.Enderecos;

/// <summary>
/// Configuração do ViaCEP — BaseUrl FIXA por configuração (nunca vinda do cliente:
/// anti-SSRF, SECURITY.md §6). Defaults de desenvolvimento, sobrescrevíveis por
/// ViaCep__* (ver .env.example).
/// </summary>
public sealed class ViaCepOpcoes
{
    public const string Secao = "ViaCep";
    public string BaseUrl { get; set; } = "https://viacep.com.br/";
    public int TimeoutSegundos { get; set; } = 10;
    public int CacheMinutos { get; set; } = 30;
}

/// <summary>Resposta do ViaCEP. "erro" pode chegar como bool OU string (histórico do serviço).</summary>
internal sealed class ViaCepResposta
{
    [JsonPropertyName("cep")] public string Cep { get; set; } = string.Empty;
    [JsonPropertyName("logradouro")] public string Logradouro { get; set; } = string.Empty;
    [JsonPropertyName("complemento")] public string Complemento { get; set; } = string.Empty;
    [JsonPropertyName("bairro")] public string Bairro { get; set; } = string.Empty;
    [JsonPropertyName("localidade")] public string Localidade { get; set; } = string.Empty;
    [JsonPropertyName("uf")] public string Uf { get; set; } = string.Empty;

    [JsonPropertyName("erro")]
    [JsonConverter(typeof(BooleanoFlexivelJsonConverter))]
    public bool Erro { get; set; }
}

/// <summary>ViaCEP já devolveu "erro": true e "erro": "true" em épocas diferentes.</summary>
internal sealed class BooleanoFlexivelJsonConverter : JsonConverter<bool>
{
    public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            JsonTokenType.String => bool.TryParse(reader.GetString(), out var valor) && valor,
            _ => false,
        };

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) =>
        writer.WriteBooleanValue(value);
}

/// <summary>
/// Cliente HTTP tipado do ViaCEP (ADR-007). Traduz o contrato externo para o interno;
/// SEMPRE chamado com CEP já normalizado em 8 dígitos.
/// Retornos: DadosCep (sucesso) · null (CEP inexistente) · exceções para falha de formato.
/// Falhas de transporte/timeout/JSON sobem cruas — o serviço de cache as mapeia para ServicoIndisponivelException.
/// </summary>
public sealed class ViaCepCliente(HttpClient http)
{
    private static readonly JsonSerializerOptions OpcoesJson = new();

    public async Task<DadosCep?> ConsultarAsync(string cepNormalizado, CancellationToken cancellationToken)
    {
        using var resposta = await http.GetAsync($"ws/{cepNormalizado}/json/", cancellationToken);

        if (resposta.StatusCode == HttpStatusCode.NotFound)
            return null;

        if (resposta.StatusCode == HttpStatusCode.BadRequest)
            throw new ErroValidacaoException(new Dictionary<string, string[]>
            {
                ["cep"] = ["CEP inválido para o serviço de consulta."],
            });

        resposta.EnsureSuccessStatusCode(); // 5xx/4xx restantes → HttpRequestException

        var corpo = await resposta.Content.ReadAsStringAsync(cancellationToken);
        var dados = JsonSerializer.Deserialize<ViaCepResposta>(corpo, OpcoesJson)
            ?? throw new InvalidOperationException("Corpo vazio do ViaCEP.");

        if (dados.Erro)
            return null;

        return new DadosCep(
            Normalizar(dados.Cep),
            dados.Logradouro,
            dados.Complemento,
            dados.Bairro,
            dados.Localidade,
            dados.Uf);
    }

    private static string Normalizar(string cep) =>
        new((cep ?? string.Empty).Where(char.IsDigit).ToArray());
}

/// <summary>
/// Proxy ViaCEP com cache em memória (ADR-012 — diferencial do desafio): valida o
/// formato ANTES de chamar HTTP; cacheia apenas SUCESSOS; mapeia toda falha externa
/// para ServicoIndisponivelException (RN-10: ViaCEP fora não derruba o cadastro).
/// </summary>
public sealed class ViaCepConsultaServico(IMemoryCache cache, ViaCepCliente cliente, ViaCepOpcoes opcoes)
    : IConsultaCepServico
{
    public async Task<DadosCep> ConsultarAsync(string cep, CancellationToken cancellationToken)
    {
        var normalizado = ValidadorEndereco.NormalizarCep(cep);
        if (normalizado.Length != ValidadorEndereco.DigitosCep)
            throw new ErroValidacaoException(new Dictionary<string, string[]>
            {
                ["cep"] = ["O CEP deve conter 8 dígitos."],
            });

        var chaveCache = $"viacep:{normalizado}";
        if (cache.TryGetValue(chaveCache, out DadosCep? emCache) && emCache is not null)
            return emCache;

        DadosCep resultado;
        try
        {
            resultado = await cliente.ConsultarAsync(normalizado, cancellationToken)
                ?? throw new NaoEncontradoException("CEP não encontrado.");
        }
        catch (HttpRequestException ex)
        {
            throw new ServicoIndisponivelException("Não foi possível consultar o serviço de CEP.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ServicoIndisponivelException("A consulta de CEP excedeu o tempo limite.", ex);
        }
        catch (JsonException ex)
        {
            throw new ServicoIndisponivelException("O serviço de CEP retornou uma resposta inválida.", ex);
        }
        catch (InvalidOperationException ex)
        {
            throw new ServicoIndisponivelException("O serviço de CEP retornou uma resposta inválida.", ex);
        }

        cache.Set(chaveCache, resultado, TimeSpan.FromMinutes(opcoes.CacheMinutos));
        return resultado;
    }
}
