using Destructor.Application;
using Destructor.Application.Access;
using Destructor.Domain;
using Destructor.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Destructor.Fixture;

// Local UI tests run the real HTTP endpoints against disposable SQLite.
// Only the identity provider is replaced. No production service references this assembly.
internal sealed class LocalApi(bool alternateAccounts) : WebApplicationFactory<Program>
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("destructor-fixture-");
    private static readonly ExternalAccount TestAccount = new("testclient01", "100001");

    public static async Task Main(string[] args)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        await using var api = new LocalApi(args.Contains("--alternate-accounts"));
        api.UseKestrel(54176);
        using var client = api.CreateClient();
        if (!args.Contains("--empty"))
            api.Seed(args.Contains("--long") ? 100 : 0);

        Console.WriteLine("Local API ready at http://127.0.0.1:54176");
        var stop = new TaskCompletionSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.TrySetResult(); };
        var signal = Environment.GetEnvironmentVariable("DESTRUCTOR_TEST_STOP");
        while (!stop.Task.IsCompleted && (signal == null || !File.Exists(signal)))
            await Task.Delay(250);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("DatabasePath", Path.Combine(root.FullName, "test.db"));
        builder.UseSetting("Yandex:ClientId", TestAccount.ClientId);
        builder.UseSetting("Yandex:ClientSecret", "fixture-only");
        builder.UseSetting("Yandex:RedirectUri", "https://tasks.example.org/api/v1/auth/yandex/callback");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.ConfigureServices(services => services.AddSingleton<IIdentityProvider>(new TestIdentity(alternateAccounts)));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && root.Exists)
            root.Delete(recursive: true);
    }

    private void Seed(int more)
    {
        var store = new SqliteTaskStore(Services.GetRequiredService<SqliteDatabase>(), TestAccount);
        var tasks = new TaskService(store, TimeProvider.System);
        long version = 0;
        void Add(string name, TaskIcon icon, string? note = null, TaskList list = TaskList.Required)
        {
            version = tasks.Create(version, name, note, list, null, icon).Revision;
        }
        Add("Согласовать смету", TaskIcon.Document, "Проверить стоимость доставки");
        Add("Забрать заказ", TaskIcon.Package);
        Add("Оплатить интернет", TaskIcon.House);
        Add("Записаться в сервис", TaskIcon.Auto);
        Add("Отправить документы", TaskIcon.Mail);
        Add("Разобрать фото", TaskIcon.Camera, "С поездки на север", TaskList.Pile);
        Add("Купить кофе", TaskIcon.Coffee, null, TaskList.Pile);
        Add("Выбрать светильник", TaskIcon.Light, null, TaskList.Pile);
        Add("Прочитать книгу", TaskIcon.Book, null, TaskList.Pile);
        Add("Настроить велосипед", TaskIcon.Tools, null, TaskList.Pile);
        for (var i = 0; i < more; i++)
            Add($"Поездка на север. День {i + 1}", TaskIcon.Pine);
    }

    private sealed class TestIdentity(bool alternate) : IIdentityProvider
    {
        private int logins;
        public string ClientId => TestAccount.ClientId;

        public Task<ExternalAccount> IdentifyAsync(string code, string verifier, CancellationToken cancellationToken)
        {
            if (code != "00+test/Code=")
                throw new IdentityRejectedException();
            var second = alternate && Interlocked.Increment(ref logins) % 2 == 0;
            return Task.FromResult(second ? TestAccount with { UserId = "100002" } : TestAccount);
        }
    }
}
