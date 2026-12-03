using Aniversarios.Application.Usuarios;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// Controller FINO (AGENTS.md §3): sem regra de negócio — apenas ligação HTTP ↔ caso
/// de uso. Erros de domínio são convertidos em ProblemDetails pelo TratadorGlobalExcecoes.
/// </summary>
[ApiController]
[Route("api/v1/usuarios")]
[Produces("application/json")]
public class UsuariosController(
    CriarUsuario criar,
    ListarUsuarios listar,
    ObterUsuario obter,
    AtualizarUsuario atualizar,
    ExcluirUsuario excluir) : ControllerBase
{
    /// <summary>Cria usuário com ao menos um endereço. 201 / 400 / 409.</summary>
    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] UsuarioCriarRequest requisicao, CancellationToken cancellationToken)
    {
        var resposta = await criar.ExecutarAsync(requisicao, cancellationToken);
        return CreatedAtAction(nameof(ObterPorId), new { id = resposta.Id }, resposta);
    }

    /// <summary>Lista paginada com filtros (nome, email, genero, mesAniversario). 200.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanhoPagina = ListarUsuarios.TamanhoPaginaPadrao,
        [FromQuery] string? nome = null,
        [FromQuery] string? email = null,
        [FromQuery] string? genero = null,
        [FromQuery] int? mesAniversario = null,
        CancellationToken cancellationToken = default)
    {
        var resposta = await listar.ExecutarAsync(pagina, tamanhoPagina, nome, email, genero, mesAniversario, cancellationToken);
        return Ok(resposta);
    }

    /// <summary>Detalha usuário com endereços. 200 / 404.</summary>
    [HttpGet("{id:long}")]
    public async Task<IActionResult> ObterPorId(long id, CancellationToken cancellationToken)
        => Ok(await obter.ExecutarAsync(id, cancellationToken));

    /// <summary>Atualiza dados pessoais. 200 / 400 / 404 / 409.</summary>
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Atualizar(long id, [FromBody] UsuarioAtualizarRequest requisicao, CancellationToken cancellationToken)
        => Ok(await atualizar.ExecutarAsync(id, requisicao, cancellationToken));

    /// <summary>Remove usuário (cascade de endereços e notificações). 204 / 404.</summary>
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Excluir(long id, CancellationToken cancellationToken)
    {
        await excluir.ExecutarAsync(id, cancellationToken);
        return NoContent();
    }
}
