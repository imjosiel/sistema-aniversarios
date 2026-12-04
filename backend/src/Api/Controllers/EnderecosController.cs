using Aniversarios.Application.Enderecos;
using Microsoft.AspNetCore.Mvc;

namespace Aniversarios.Api.Controllers;

/// <summary>
/// Endereços aninhados ao usuário (o vínculo vem da rota e é validado no caso de
/// uso — anti-IDOR). Troca de principal apenas via PATCH /principal (atômica).
/// </summary>
[ApiController]
[Route("api/v1/usuarios/{usuarioId:long}/enderecos")]
[Produces("application/json")]
public class EnderecosController(
    AdicionarEndereco adicionar,
    AtualizarEndereco atualizar,
    DefinirEnderecoPrincipal definirPrincipal,
    RemoverEndereco remover) : ControllerBase
{
    /// <summary>Adiciona endereço (entra como NÃO principal).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(EnderecoResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Adicionar(long usuarioId, [FromBody] EnderecoRequest requisicao, CancellationToken cancellationToken)
    {
        var resposta = await adicionar.ExecutarAsync(usuarioId, requisicao, cancellationToken);
        return CreatedAtAction(nameof(UsuariosController.ObterPorId), "Usuarios", new { id = usuarioId }, resposta);
    }

    /// <summary>Atualiza dados do endereço; principal não é alterado.</summary>
    [HttpPut("{enderecoId:long}")]
    [ProducesResponseType(typeof(EnderecoResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Atualizar(long usuarioId, long enderecoId, [FromBody] EnderecoRequest requisicao, CancellationToken cancellationToken)
        => Ok(await atualizar.ExecutarAsync(usuarioId, enderecoId, requisicao, cancellationToken));

    /// <summary>Define como principal de forma atômica.</summary>
    [HttpPatch("{enderecoId:long}/principal")]
    [ProducesResponseType(typeof(EnderecoResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DefinirPrincipal(long usuarioId, long enderecoId, CancellationToken cancellationToken)
        => Ok(await definirPrincipal.ExecutarAsync(usuarioId, enderecoId, cancellationToken));

    /// <summary>Remove endereço; o único não pode ser removido.</summary>
    [HttpDelete("{enderecoId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Remover(long usuarioId, long enderecoId, CancellationToken cancellationToken)
    {
        await remover.ExecutarAsync(usuarioId, enderecoId, cancellationToken);
        return NoContent();
    }
}
