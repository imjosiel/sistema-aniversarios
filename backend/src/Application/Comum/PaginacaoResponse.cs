namespace Aniversarios.Application.Comum;

/// <summary>
/// Envelope padrão de listagens (API_CONTRACT.md §1): paginação pelo servidor,
/// com total e número de páginas para o frontend.
/// </summary>
public sealed record PaginacaoResponse<T>(
    IReadOnlyList<T> Itens,
    int Pagina,
    int TamanhoPagina,
    int TotalDeItens,
    int TotalDePaginas);
