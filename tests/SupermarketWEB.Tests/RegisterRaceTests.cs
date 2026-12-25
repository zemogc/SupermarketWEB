using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SupermarketWEB.Data;
using SupermarketWEB.Models;
using SupermarketWEB.Tests.Infrastructure;

namespace SupermarketWEB.Tests;

/// <summary>
/// Doble envío del formulario de registro: otra petición crea la misma cuenta entre la
/// comprobación del correo y el guardado.
/// </summary>
public class RegisterRaceTests(RegisterRaceTests.RacingRegistrationFactory factory)
    : IClassFixture<RegisterRaceTests.RacingRegistrationFactory>
{
    [Fact]
    public async Task Register_WhenSameEmailIsCreatedConcurrently_ShowsValidationErrorInsteadOf500()
    {
        var client = factory.CreateBrowserClient();

        var response = await client.SubmitFormAsync("/Account/Register", new Dictionary<string, string>
        {
            ["Input.FullName"] = "Doble Clic",
            ["Input.Email"] = RacingRegistrationFactory.Email,
            ["Input.Password"] = "ClaveSegura1",
            ["Input.ConfirmPassword"] = "ClaveSegura1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Ya existe una cuenta con este correo.", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await factory.WithContextAsync(db => db.Users.CountAsync(u => u.Email == RacingRegistrationFactory.Email)));
    }

    public sealed class RacingRegistrationFactory : SupermarketWebFactory
    {
        public const string Email = "doble-clic@example.com";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<SupermarketContext>(o => o.AddInterceptors(new ConcurrentRegistrationInterceptor())));
        }
    }

    /// <summary>Antes de guardar la primera cuenta nueva, otra conexión registra el mismo correo.</summary>
    private sealed class ConcurrentRegistrationInterceptor : SaveChangesInterceptor
    {
        private int _fired;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var context = eventData.Context!;
            var pending = context.ChangeTracker.Entries<User>().Any(e => e.State == EntityState.Added && e.Entity.Email == RacingRegistrationFactory.Email);

            if (pending && Interlocked.Exchange(ref _fired, 1) == 0)
            {
                var options = new DbContextOptionsBuilder<SupermarketContext>()
                    .UseSqlite(context.Database.GetConnectionString())
                    .Options;
                await using var other = new SupermarketContext(options);
                other.Users.Add(new User { Email = RacingRegistrationFactory.Email, FullName = "Primer envío", PasswordHash = "x", CreatedAtUtc = DateTime.UtcNow });
                await other.SaveChangesAsync(cancellationToken);
            }

            return result;
        }
    }
}
