using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SupermarketWEB.Data;
using SupermarketWEB.Models;
using SupermarketWEB.Tests.Infrastructure;

namespace SupermarketWEB.Tests;

/// <summary>
/// Dos administradores se quitan el rol (o se desactivan) el uno al otro a la vez: la petición de
/// uno ya pasó la autenticación cuando la del otro se confirma. Siempre debe quedar un administrador activo.
/// </summary>
public class LastAdminRaceTests(LastAdminRaceTests.RacingAdminsFactory factory)
    : IClassFixture<LastAdminRaceTests.RacingAdminsFactory>
{
    private const string Password = "ClaveAdmin123";

    /// <summary>Crea un segundo administrador, inicia su sesión y deja preparada la carrera.</summary>
    private async Task<(HttpClient Client, string Email, int DemoAdminId)> SecondAdminAsync(string otherChange)
    {
        var client = factory.CreateBrowserClient();
        var email = $"admin-{Guid.NewGuid():N}@example.com";
        await client.SubmitFormAsync("/Account/Register", new Dictionary<string, string>
        {
            ["Input.FullName"] = "Segunda administradora",
            ["Input.Email"] = email,
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
        });
        await factory.WithContextAsync(db => db.Users.Where(u => u.Email == email)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.Admin)));

        client = factory.CreateBrowserClient();
        await client.LoginAsync(email, Password);

        var demoAdminId = await factory.WithContextAsync(db =>
            db.Users.Where(u => u.Email == DbInitializer.DemoUserEmail).Select(u => u.Id).SingleAsync());

        // Mientras se procesa la petición de la segunda administradora, la otra la degrada o la desactiva.
        factory.Interceptor.Arm(email, otherChange);
        return (client, email, demoAdminId);
    }

    private Task<int> ActiveAdminsAsync() =>
        factory.WithContextAsync(db => db.Users.CountAsync(u => u.Role == UserRole.Admin && u.IsActive));

    private Task RestoreAsync(int demoAdminId) =>
        factory.WithContextAsync(db => db.Users.Where(u => u.Id == demoAdminId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.Admin).SetProperty(u => u.IsActive, true)));

    [Fact]
    public async Task ChangeRole_WhenBothAdminsDemoteEachOtherAtOnce_KeepsOneAdmin()
    {
        var (client, _, demoAdminId) = await SecondAdminAsync("\"Role\" = 'Cashier'");

        await client.SubmitFormAsync($"/Users?handler=ChangeRole&id={demoAdminId}", new Dictionary<string, string>
        {
            ["role"] = nameof(UserRole.Cashier),
        }, formPageUrl: "/Users");

        Assert.True(factory.Interceptor.Fired);
        Assert.Equal(1, await ActiveAdminsAsync());
        Assert.Equal(UserRole.Admin, await factory.WithContextAsync(db => db.Users.Where(u => u.Id == demoAdminId).Select(u => u.Role).SingleAsync()));
        await RestoreAsync(demoAdminId);
    }

    [Fact]
    public async Task SetActive_WhenBothAdminsDeactivateEachOtherAtOnce_KeepsOneAdmin()
    {
        var (client, _, demoAdminId) = await SecondAdminAsync("\"IsActive\" = 0");

        await client.SubmitFormAsync($"/Users?handler=SetActive&id={demoAdminId}&active=False",
            new Dictionary<string, string>(), formPageUrl: "/Users");

        Assert.True(factory.Interceptor.Fired);
        Assert.Equal(1, await ActiveAdminsAsync());
        Assert.True(await factory.WithContextAsync(db => db.Users.Where(u => u.Id == demoAdminId).Select(u => u.IsActive).SingleAsync()));
        await RestoreAsync(demoAdminId);
    }

    public sealed class RacingAdminsFactory : SupermarketWebFactory
    {
        public ConcurrentAdminChangeInterceptor Interceptor { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<SupermarketContext>(o => o.AddInterceptors(Interceptor)));
        }
    }

    /// <summary>
    /// Justo antes de la primera escritura sobre la tabla de usuarios, otra conexión aplica el
    /// cambio de la otra administradora (como si su petición se hubiera confirmado un instante antes).
    /// </summary>
    public sealed class ConcurrentAdminChangeInterceptor : DbCommandInterceptor
    {
        private string? _email;
        private string? _change;
        private int _armed;

        public bool Fired { get; private set; }

        public void Arm(string email, string change)
        {
            _email = email;
            _change = change;
            Fired = false;
            Interlocked.Exchange(ref _armed, 1);
        }

        private async Task FireAsync(DbCommand command)
        {
            if (!command.CommandText.Contains("UPDATE \"Users\"", StringComparison.Ordinal) || Interlocked.Exchange(ref _armed, 0) == 0)
            {
                return;
            }

            await using var other = new SqliteConnection(command.Connection!.ConnectionString);
            await other.OpenAsync();
            await using var update = other.CreateCommand();
            update.CommandText = $"UPDATE \"Users\" SET {_change}, \"SecurityStamp\" = 'carrera' WHERE \"Email\" = $email";
            update.Parameters.AddWithValue("$email", _email);
            await update.ExecuteNonQueryAsync();
            Fired = true;
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            await FireAsync(command);
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await FireAsync(command);
            return result;
        }
    }
}
