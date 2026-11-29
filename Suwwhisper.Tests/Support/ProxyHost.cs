using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Suwwhisper.Api;
using Suwwhisper.Desktop;
using Suwwhisper.Settings;

namespace Suwwhisper.Tests.Support;

internal sealed class ProxyHost(AppPaths paths) : IAsyncDisposable
{
    public const string TestKeyConfig = "[openrouter]\napi_key_env = \"SUWWHISPER_TEST_KEY\"\n";

    private WebApplication? _app;
    private HttpClient? _client;

    public AppPaths Paths { get; } = paths;
    public HttpClient Client => _client ?? throw new InvalidOperationException("Host not started");
    public FakeOpenRouter OpenRouter { get; } = new();
    public RecordingNotifier Notifier { get; } = new();
    public FakeWindow Window { get; } = new();
    public FakeRecorder Recorder { get; } = new();
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero));

    public static async Task<ProxyHost> Start(string extraConfig = "", bool writeConfig = true)
    {
        var root = Path.Combine(Path.GetTempPath(), "suwwhisper-tests", Guid.NewGuid().ToString("N"));
        var host = new ProxyHost(new AppPaths(Path.Combine(root, "config"), Path.Combine(root, "data"), Path.Combine(root, "state")));
        if (writeConfig)
        {
            host.WriteConfig(extraConfig.Contains("[openrouter]", StringComparison.Ordinal) ? extraConfig : TestKeyConfig + extraConfig);
        }
        Environment.SetEnvironmentVariable("SUWWHISPER_TEST_KEY", "test-key");
        host._app = ServerApp.Build([], host.Paths, builder =>
        {
            builder.WebHost.UseTestServer();
            builder.Services.Replace(ServiceDescriptor.Singleton<Notifier>(host.Notifier));
            builder.Services.Replace(ServiceDescriptor.Singleton<WindowProbe>(host.Window));
            builder.Services.Replace(ServiceDescriptor.Singleton<Recorder>(host.Recorder));
            builder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider>(host.Clock));
            builder.Services.AddHttpClient("openrouter").ConfigurePrimaryHttpMessageHandler(() => host.OpenRouter);
        });
        await host._app.StartAsync();
        host._client = host._app.GetTestClient();
        return host;
    }

    public static async Task<ProxyHost> StartWithShippedConfig()
    {
        var shipped = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "config.toml"));
        return await Start(shipped.Replace("\"OPENROUTER_API_KEY\"", "\"SUWWHISPER_TEST_KEY\"", StringComparison.Ordinal));
    }

    public void WriteConfig(string toml)
    {
        Directory.CreateDirectory(Paths.ConfigDir);
        File.WriteAllText(Paths.ConfigFile, toml);
    }

    public Task<HttpResponseMessage> Transcribe(double seconds = 2) => Transcribe(Wav.Tone(seconds));

    public async Task<HttpResponseMessage> Transcribe(byte[] wav)
    {
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(wav);
        using var model = new StringContent("suwwhisper");
        file.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        form.Add(file, "file", "audio.wav");
        form.Add(model, "model");
        return await Client.PostAsync(new Uri("/v1/audio/transcriptions", UriKind.Relative), form);
    }

    public async Task<string> Cleanup(string text)
    {
        var body = new JsonObject
        {
            ["model"] = "suwwhisper",
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = "whisrs system prompt" },
                new JsonObject { ["role"] = "user", ["content"] = $"Selected text:\n{text}\n\nInstruction: suwwhisper" }
            ),
        };
        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var response = await Client.PostAsync(new Uri("/v1/chat/completions", UriKind.Relative), content);
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync());
        return json?["choices"]?[0]?["message"]?["content"]?.GetValue<string>() ?? "";
    }

    public async Task RecordStart()
    {
        using var response = await Client.PostAsync(new Uri("/control/record-start", UriKind.Relative), null);
        response.EnsureSuccessStatusCode();
    }

    public async Task ResetDaily()
    {
        using var response = await Client.PostAsync(new Uri("/control/reset-daily", UriKind.Relative), null);
        response.EnsureSuccessStatusCode();
    }

    public async Task Correct()
    {
        using var response = await Client.PostAsync(new Uri("/control/correct", UriKind.Relative), null);
        response.EnsureSuccessStatusCode();
    }

    public async Task<string> Dictate(string transcript = "yyy hej, będę o siódmej")
    {
        OpenRouter.Transcript = transcript;
        await RecordStart();
        using var transcribed = await Transcribe();
        transcribed.EnsureSuccessStatusCode();
        return await Cleanup(transcript);
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}
