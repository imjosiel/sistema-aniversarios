namespace Aniversarios.Domain.Comum;

/// <summary>
/// Contrato de erros de domínio: a API mapeia cada tipo para um status HTTP
/// (TratadorGlobalExcecoes). Camadas de apresentação NUNCA criam essas exceções
/// diretamente — elas são lançadas pelos casos de uso/domínio.
/// </summary>
/// <remarks>
/// Mapeamento (contrato do API_CONTRACT.md §1):
/// - <see cref="ErroValidacaoException"/>  → 400 Bad Request (erros por campo);
/// - <see cref="NaoEncontradoException"/>  → 404 Not Found;
/// - <see cref="ConflitoException"/>       → 409 Conflict (ex.: e-mail duplicado, RN-01);
/// - <see cref="RegraNegocioException"/>   → 422 Unprocessable Entity (ex.: RN-13, único endereço).
/// </remarks>
public class ErroValidacaoException : Exception
{
    /// <summary>Erros por campo, em português, para exibição junto ao campo no frontend.</summary>
    public IReadOnlyDictionary<string, string[]> Erros { get; }

    public ErroValidacaoException(IDictionary<string, string[]> erros)
        : base("Um ou mais campos são inválidos.")
    {
        Erros = new Dictionary<string, string[]>(erros, StringComparer.OrdinalIgnoreCase);
    }
}

/// <summary>Recurso inexistente (404). Nunca expõe detalhes internos.</summary>
public class NaoEncontradoException : Exception
{
    public NaoEncontradoException(string mensagem) : base(mensagem) { }
}

/// <summary>Conflito de regra de negócio ou integridade conhecida (409).</summary>
public class ConflitoException : Exception
{
    public ConflitoException(string mensagem) : base(mensagem) { }
}

/// <summary>Regra de negócio violada (422) — ex.: remover o único endereço (RN-13).</summary>
public class RegraNegocioException : Exception
{
    public RegraNegocioException(string mensagem) : base(mensagem) { }
}

/// <summary>
/// Credenciais inválidas (401). Mensagem GENÉRICA de propósito: o cliente não deve
/// saber se o e-mail ou a senha está errado (evita enumeração de contas).
/// </summary>
public class AutenticacaoException : Exception
{
    public AutenticacaoException() : base("Credenciais inválidas.") { }
}

/// <summary>
/// Serviço externo indisponível/inválido (502 Bad Gateway) — ViaCEP fora, timeout,
/// resposta corrompida (RN-10: nunca derruba o cadastro; frontend permite preenchimento manual).
/// </summary>
public class ServicoIndisponivelException : Exception
{
    public ServicoIndisponivelException(string mensagem, Exception? interna = null) : base(mensagem, interna) { }
}
