using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Mongo2Go;
using MongoDB.Driver;
using myWebApi1.Data;
using myWebApi1.Models;
using myWebApi1.Settings;

namespace myWebApi1.IntegrationTests;

/// <summary>Запускає API в пам'яті та замінює робочу MongoDB на тимчасову (Mongo2Go).</summary>
public class ClinicApiFactory : WebApplicationFactory<Program>
{
    private const string DatabaseName = "VetClinicTestDb";
    private readonly MongoDbRunner _runner = MongoDbRunner.Start(logger: NullLogger.Instance);

    public IMongoDatabase Database => new MongoClient(_runner.ConnectionString).GetDatabase(DatabaseName);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services => services.PostConfigure<MongoDbSettings>(settings =>
        {
            settings.ConnectionString = _runner.ConnectionString;
            settings.DatabaseName = DatabaseName;
        }));
    }

    /// <summary>Очищує всі колекції та додає однаковий початковий набір даних.</summary>
    public async Task ResetDatabaseAsync()
    {
        await Database.Client.DropDatabaseAsync(DatabaseName);
        await DataSeeder.SeedAsync(Services);
    }

    public IMongoCollection<Veterinarian> Veterinarians =>
        Database.GetCollection<Veterinarian>(CollectionNames.Veterinarians);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _runner.Dispose();
    }
}
