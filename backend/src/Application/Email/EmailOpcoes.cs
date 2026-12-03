namespace Aniversarios.Application.Email;

/// <summary>Remetente dos e-mails (Email__Remetente / Email__NomeRemetente — configurável, §5.2).</summary>
public sealed class EmailOpcoes
{
    public const string Secao = "Email";
    public string Remetente { get; set; } = "nao-responder@exemplo.local";
    public string NomeRemetente { get; set; } = "Sistema de Aniversários";
}
