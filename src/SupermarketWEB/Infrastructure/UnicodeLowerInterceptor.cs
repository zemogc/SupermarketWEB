using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace SupermarketWEB.Infrastructure;

/// <summary>
/// Registra en cada conexión SQLite la función <c>unicode_lower</c>, que pasa a minúsculas también las
/// letras con tilde y la Ñ.
/// </summary>
/// <remarks>
/// lower() de SQLite solo convierte ASCII: «Álvarez» seguía empezando por «Á» y la búsqueda «Álvarez»
/// (que llega como «álvarez») no lo encontraba. Los buscadores comparan con esta función en la base de
/// datos, sin traer las tablas a memoria, para que la paginación siga en SQL.
/// </remarks>
public sealed class UnicodeLowerInterceptor : DbConnectionInterceptor
{
    public const string FunctionName = "unicode_lower";

    public static readonly UnicodeLowerInterceptor Instance = new();

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) => Register(connection);

    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        Register(connection);
        return Task.CompletedTask;
    }

    private static void Register(DbConnection connection)
    {
        if (connection is SqliteConnection sqlite)
        {
            sqlite.CreateFunction<string?, string?>(FunctionName, value => value?.ToLowerInvariant(), isDeterministic: true);
        }
    }
}
