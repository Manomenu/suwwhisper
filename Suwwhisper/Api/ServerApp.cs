using Suwwhisper.Dataset;
using Suwwhisper.Desktop;
using Suwwhisper.Dictation;
using Suwwhisper.OpenRouter;
using Suwwhisper.Settings;
using Suwwhisper.Spending;

namespace Suwwhisper.Api;

internal static class ServerApp
{
    public const string DefaultUrl = "http://127.0.0.1:8787";

    public static WebApplication Build(string[] args, AppPaths paths, Action<WebApplicationBuilder>? customize = null)
    {
        var builder = WebApplication.CreateSlimBuilder(
            new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory }
        );
        builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("SUWWHISPER_URL") ?? DefaultUrl);
        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<Notifier, DesktopNotifier>();
        builder.Services.AddSingleton<WindowProbe, GnomeShellProbe>();
        builder.Services.AddSingleton<Recorder, WhisrsRecorder>();
        AddCore(builder.Services);
        customize?.Invoke(builder);
        var app = builder.Build();
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapDictation();
        app.Lifetime.ApplicationStarted.Register(() => _ = Warmup.Run(app.Services, app.Lifetime.ApplicationStopping));
        return app;
    }

    public static void AddCore(IServiceCollection services)
    {
        services.AddHttpClient("openrouter", client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddSingleton(provider =>
        {
            var notifier = provider.GetRequiredService<Notifier>();
            var source = new ConfigSource(provider.GetRequiredService<AppPaths>(), error =>
                notifier.Notify("Błąd w config.toml", $"{error}\nObowiązują ostatnie poprawne ustawienia")
            );
            source.EnsureFiles();
            return source;
        });
        services.AddSingleton(provider => new CleanupPrompt(provider.GetRequiredService<AppPaths>()));
        services.AddSingleton(provider =>
        {
            var configs = provider.GetRequiredService<ConfigSource>();
            return new OpenRouterClient(
                provider.GetRequiredService<IHttpClientFactory>().CreateClient("openrouter"),
                () => configs.Current().Openrouter.BaseUrl,
                () => Environment.GetEnvironmentVariable(configs.Current().Openrouter.ApiKeyEnv)
            );
        });
        services.AddSingleton(provider =>
        {
            var configs = provider.GetRequiredService<ConfigSource>();
            return new PriceList(provider.GetRequiredService<IHttpClientFactory>().CreateClient("openrouter"), () =>
                configs.Current().Openrouter.BaseUrl
            );
        });
        services.AddSingleton(provider => new CostLedger(provider.GetRequiredService<AppPaths>().CostLog));
        services.AddSingleton(provider => new SpendGuard(
            provider.GetRequiredService<CostLedger>(),
            provider.GetRequiredService<AppPaths>().WarningsFile
        ));
        services.AddSingleton(provider =>
        {
            var paths = provider.GetRequiredService<AppPaths>();
            return new DatasetStore(paths.DatasetFile, paths.AudioDir);
        });
        services.AddSingleton<DictationJournal>();
        services.AddSingleton<DictationFlow>();
    }
}
