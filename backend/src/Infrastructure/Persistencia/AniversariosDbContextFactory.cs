using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Aniversarios.Infrastructure.Persistencia;

/// <summary>
/// Fábrica usada APENAS em tempo de design (dotnet-ef migrations).
/// *Porquê:* permite gerar migrations sem subir a API; usa a variável de ambiente
/// ConnectionStrings__Postgres quando presente, ou a string do compose local como
/// padrão (mesmos valores de .env.example — nenhum segredo real).
/// </summary>
public sealed class AniversariosDbContextFactory : IDesignTimeDbContextFactory<AniversariosDbContext>
{
    public AniversariosDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Port=5432;Database=aniversarios;Username=app_user;Password=app_password_local";

        var options = new DbContextOptionsBuilder<AniversariosDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new AniversariosDbContext(options);
    }
}
