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
    /// <summary>Adiciona endereço (entra como NÃO principal). 201 / 400 / 404.</summary>
    [HttpPost]
    public async Task<IActionResult> Adicionar(long usuarioId, [FromBody] EnderecoRequest requisicao, CancellationToken cancellationToken)
    {
        var resposta = await adicionar.ExecutarAsync(usuarioId, requisicao, cancellationToken);
        return CreatedAtAction(nameof(UsuariosController.ObterPorId), "Usuarios", new { id = usuarioId }, resposta);
    }

    /// <summary>Atualiza dados do endereço. 200 / 400 / 404.</summary>
    [HttpPut("{enderecoId:long}")]
    public async Task<IActionResult> Atualizar(long usuarioId, long enderecoId, [FromBody] EnderecoRequest requisicao, CancellationToken cancellationToken)
        => Ok(await atualizar.ExecutarAsync(usuarioId, enderecoId, requisicao, cancellationToken));

    /// <summary>Define como principal de forma atômica. 200 / 404.</summary>
    [HttpPatch("{enderecoId:long}/principal")]
    public async Task<IActionResult> DefinirPrincipal(long usuarioId, long enderecoId, CancellationToken cancellationToken)
        => Ok(await definirPrincipal.ExecutarAsync(usuarioId, enderecoId, cancellationToken));

    /// <summary>Remove endereço. 204 / 404 / 422 (único endereço).</summary>
    [HttpDelete("{enderecoId:long}")]
    public async Task<IActionResult> Remover(long usuarioId, long enderecoId, CancellationToken cancellationToken)
    {
        await remover.ExecutarAsync(usuarioId, enderecoId, cancellationToken);
        return NoContent();
    }
}
