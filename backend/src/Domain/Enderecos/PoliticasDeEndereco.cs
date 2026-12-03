using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;

namespace Aniversarios.Domain.Enderecos;

/// <summary>
/// Políticas do endereço principal (RN-03/RN-04/RN-13 + decisões aprovadas em DECISIONS.md):
/// - o PRIMEIRO endereço do usuário torna-se principal automaticamente;
/// - um endereço adicionado depois entra como NÃO principal;
/// - não é permitido remover o ÚNICO endereço (422);
/// - remover o principal promove o MAIS ANTIGO restante (menor Id — identity sequencial);
/// - trocar o principal desmarca o anterior na MESMA operação lógica (a atomicidade
///   do banco é garantida pela transação única do caso de uso, RN-04).
/// O índice parcial único no banco protege contra corridas; estas políticas garantem
/// o estado desejado no caminho feliz.
/// </summary>
public static class PoliticasDeEndereco
{
    public static void GarantirPrincipalAoCriar(IReadOnlyList<Endereco> enderecos, DateTime agoraUtc)
    {
        var marcados = enderecos.Count(e => e.Principal);
        if (marcados > 1)
            throw new ErroValidacaoException(new Dictionary<string, string[]>
            {
                ["enderecos"] = ["Apenas um endereço pode ser principal."],
            });

        if (marcados == 0 && enderecos.Count > 0)
            enderecos[0].DefinirComoPrincipal(agoraUtc);
    }

    public static void TrocarPrincipal(Usuario usuario, Endereco alvo, DateTime agoraUtc)
    {
        foreach (var endereco in usuario.Enderecos)
        {
            if (endereco.Id == alvo.Id)
                endereco.DefinirComoPrincipal(agoraUtc);
            else if (endereco.Principal)
                endereco.RemoverMarcacaoPrincipal(agoraUtc);
        }
    }

    public static void AoRemover(Usuario usuario, Endereco enderecoARemover, DateTime agoraUtc)
    {
        if (usuario.Enderecos.Count == 1)
            throw new RegraNegocioException("Não é permitido remover o único endereço do usuário.");

        if (!enderecoARemover.Principal)
            return;

        var maisAntigoRestante = usuario.Enderecos
            .Where(e => e.Id != enderecoARemover.Id)
            .OrderBy(e => e.Id)
            .First();

        if (!maisAntigoRestante.Principal)
            maisAntigoRestante.DefinirComoPrincipal(agoraUtc);
    }
}
