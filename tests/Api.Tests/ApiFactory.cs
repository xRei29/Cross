using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Api.Tests;

// Запускає справжній застосунок у пам'яті, але з окремим тимчасовим файлом SQLite,
// щоб тести не чіпали реальну data/app.db.
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath;
    private readonly bool _ownsDatabase;

    // Єдиний public-конструктор: його використовує xUnit для IClassFixture
    public ApiFactory() : this(NewTempDbPath(), ownsDatabase: true)
    {
    }

    // Для тесту перезапуску: той самий файл БД використовують дві фабрики поспіль
    protected ApiFactory(string dbPath, bool ownsDatabase)
    {
        _dbPath = dbPath;
        _ownsDatabase = ownsDatabase;
    }

    public static string NewTempDbPath() =>
        Path.Combine(Path.GetTempPath(), $"crossapp-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // У Development застосунок сам застосовує міграції й наповнює порожню БД
        builder.UseEnvironment("Development");

        // Pooling=False, щоб Windows не тримав файл після зупинки застосунку
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:AppDb"] = $"Data Source={_dbPath};Pooling=False"
            }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && _ownsDatabase)
            DeleteDatabase(_dbPath);
    }

    public static void DeleteDatabase(string path)
    {
        foreach (string file in new[] { path, path + "-wal", path + "-shm" })
        {
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
