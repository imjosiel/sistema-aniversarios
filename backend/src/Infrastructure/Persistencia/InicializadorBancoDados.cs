using Aniversarios.Application.Auth;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Aniversarios.Infrastructure.Persistencia;

/// <summary>
/// Inicialização explícita da API no Compose. Uma advisory lock de sessão serializa
/// migrations + seed entre réplicas; a conexão da trava permanece aberta até o fim.
/// </summary>
public static class InicializadorBancoDados
{
    private const long ChaveLock = 741_852_963;
    private const string EmailSeed = "aniversariante.seed@example.com";

    public static async Task InicializarAsync(
        AniversariosDbContext db,
        string connectionString,
        bool semearDadosDemonstracao,
        DateOnly dataReferencia,
        ILogger? logger,
        string? adminEmail,
        string? adminSenha,
        IVerificadorSenha verificadorSenha,
        CancellationToken cancellationToken)
    {
        await using var conexaoLock = new NpgsqlConnection(connectionString);
        await conexaoLock.OpenAsync(cancellationToken);

        await using (var comandoLock = new NpgsqlCommand("SELECT pg_advisory_lock(@chave)", conexaoLock))
        {
            comandoLock.Parameters.AddWithValue("chave", ChaveLock);
            await comandoLock.ExecuteNonQueryAsync(cancellationToken);
        }

        try
        {
            logger?.LogInformation("Aplicando migrations do PostgreSQL na inicialização.");
            await db.Database.MigrateAsync(cancellationToken);

            if (semearDadosDemonstracao)
                await SemearAsync(db, dataReferencia, logger, cancellationToken);

            await SemearAdministradorAsync(db, adminEmail, adminSenha, verificadorSenha, logger, cancellationToken);
        }
        finally
        {
            if (conexaoLock.State == System.Data.ConnectionState.Open)
            {
                await using var comandoUnlock = new NpgsqlCommand("SELECT pg_advisory_unlock(@chave)", conexaoLock);
                comandoUnlock.Parameters.AddWithValue("chave", ChaveLock);
                await comandoUnlock.ExecuteNonQueryAsync(CancellationToken.None);
            }
        }
    }

    /// <summary>
    /// Admin inicial (JWT §9.2): credenciais vêm de `Auth:AdminEmail`/`Auth:AdminSenha`
    /// (env). A senha é SEMPRE re-hashed na subida — trocar a variável de ambiente
    /// atualiza o acesso; o valor em claro nunca é persistido.
    /// </summary>
    private static async Task SemearAdministradorAsync(
        AniversariosDbContext db,
        string? adminEmail,
        string? adminSenha,
        IVerificadorSenha verificadorSenha,
        ILogger? logger,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(adminEmail) && string.IsNullOrWhiteSpace(adminSenha))
            return; // sem admin configurado: login permanece desativado (falha sempre)

        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminSenha))
            throw new InvalidOperationException(
                "Auth:AdminEmail e Auth:AdminSenha devem ser configurados juntos para o login funcionar.");

        var email = adminEmail.Trim();
        var normalizado = email.ToUpperInvariant();
        var senhaHash = verificadorSenha.GerarHash(adminSenha);
        var agoraUtc = DateTime.UtcNow;

        var administrador = await db.Administradores
            .SingleOrDefaultAsync(a => a.EmailNormalizado == normalizado, cancellationToken);

        if (administrador is null)
        {
            administrador = new Administrador(email, senhaHash, agoraUtc);
            db.Administradores.Add(administrador);
        }
        else
        {
            administrador.AtualizarSenha(senhaHash, agoraUtc);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger?.LogInformation(
            "Administrador de acesso sincronizado. AdministradorId {AdministradorId}.",
            administrador.Id);
    }

    private static async Task SemearAsync(
        AniversariosDbContext db,
        DateOnly dataReferencia,
        ILogger? logger,
        CancellationToken cancellationToken)
    {
        var emailNormalizado = EmailSeed.ToUpperInvariant();
        var usuario = await db.Usuarios
            .Include(u => u.Enderecos)
            .SingleOrDefaultAsync(u => u.EmailNormalizado == emailNormalizado, cancellationToken);

        var agoraUtc = DateTime.UtcNow;
        var nascimento = dataReferencia.AddYears(-30);

        if (usuario is null)
        {
            usuario = new Usuario(
                "Aniversariante", "da Demonstração", EmailSeed,
                Genero.PrefiroNaoInformar, nascimento, agoraUtc);

            // O relacionamento faz o EF inserir usuário + endereço no mesmo SaveChanges.
            usuario.Enderecos.Add(CriarEnderecoSeed(usuarioId: 0, agoraUtc));
            db.Usuarios.Add(usuario);
        }
        else
        {
            // Reiniciar em outro dia mantém o usuário de demonstração aniversariante.
            usuario.AtualizarDadosPessoais(
                usuario.Nome, usuario.Sobrenome, usuario.Email,
                usuario.Genero, nascimento, agoraUtc);

            if (usuario.Enderecos.Count == 0)
                db.Enderecos.Add(CriarEnderecoSeed(usuario.Id, agoraUtc));
        }

        await db.SaveChangesAsync(cancellationToken);
        logger?.LogInformation(
            "Seed de demonstração aplicado. UsuarioId {UsuarioId}; data de referência {DataReferencia}.",
            usuario.Id, dataReferencia);
    }

    private static Endereco CriarEnderecoSeed(long usuarioId, DateTime agoraUtc) =>
        new(usuarioId, "01001000", "Praça da Sé", "100", null,
            "Sé", "São Paulo", "SP", principal: true, agoraUtc);
}
