using System.Globalization;
using Suwwhisper.Api;
using Suwwhisper.Dataset;
using Suwwhisper.Settings;
using Suwwhisper.Spending;

namespace Suwwhisper.Cli;

internal static class CommandLine
{
    private const string Usage = """
        suwwhisper: dyktowanie z porządkowaniem przez LLM (pośrednik dla whisrs)

          suwwhisper                                     stan i ta lista poleceń
          suwwhisper serve                               uruchamia pośrednika (robi to usługa systemd)
          suwwhisper status                              czy działa pośrednik, whisrs i rozszerzenie GNOME, dzisiejszy wydatek
          suwwhisper costs | usage                       wydatki dziś i w tym miesiącu, wg modeli
          suwwhisper reset-daily                         nowy limit dzienny od teraz (to samo co „Yes” w pigułce)
          suwwhisper demo limit|monthly|saved|warn       pokazuje pigułkę w danym stanie, do obejrzenia
          suwwhisper history [N]                         ostatnie dyktowania: co powiedziane, co wpisane, tryb, aplikacja, czas
          suwwhisper logs [N]                            logi usług suwwhisper i whisrs
          suwwhisper apps                                w jakich aplikacjach dyktujesz i jaki tryb dostają
          suwwhisper dataset export [--out PLIK]         plik do dotrenowania (format czatu, JSONL)
          suwwhisper dataset eval --stt MODEL... [--last N]
                                                          porównuje modele rozpoznawania na zapisanych nagraniach
          suwwhisper dataset prune --older-than 90d | --all
                                                          usuwa stare wpisy razem z nagraniami
        """;

    public static async Task<int> Run(string[] args)
    {
        var paths = AppPaths.FromEnvironment();
        using var terminal = Terminal.Create();
        var output = terminal.CreateLogger("suwwhisper");
        var now = TimeProvider.System.GetLocalNow();
        switch (args)
        {
            case ["serve", .. var rest]:
                if (await StatusCheck.ProxyAnswers())
                {
                    output.Fail("Pośrednik już działa (usługa systemd suwwhisper). Sprawdź: suwwhisper status");
                    return 1;
                }
                await ServerApp.Build(rest, paths).RunAsync();
                return 0;
            case []:
                var overview = await StatusCheck.Render(paths, now);
                output.Print(overview);
                output.Print(Usage);
                return 0;
            case ["status"]:
                var status = await StatusCheck.Render(paths, now);
                output.Print(status);
                return 0;
            case ["logs", .. var count]:
                return await StatusCheck.Logs(count is [var n] ? int.Parse(n, CultureInfo.InvariantCulture) : 50);
            case ["history", .. var count]:
                var store = new DatasetStore(paths.DatasetFile, paths.AudioDir);
                var history = HistoryReport.Render(
                    store.Records(),
                    store.Dictations(),
                    count is [var n2] ? int.Parse(n2, CultureInfo.InvariantCulture) : 10
                );
                output.Print(history);
                return 0;
            case ["reset-daily"]:
                if (!await StatusCheck.Post("/control/reset-daily"))
                {
                    output.Fail("Pośrednik nie działa: systemctl --user restart suwwhisper");
                    return 1;
                }
                output.Print("Limit dzienny liczy się od teraz od nowa");
                return 0;
            case ["demo", var state]:
                var shown = await StatusCheck.Demo(state);
                output.Print(shown);
                return 0;
            case ["costs"] or ["usage"]:
                var line = Costs(paths, now).TrimEnd();
                output.Print(line);
                return 0;
            case ["apps"]:
                var apps = AppsReport.Render(
                    AppsReport.Usage(new DatasetStore(paths.DatasetFile, paths.AudioDir).Dictations(), Config(paths).Modes)
                );
                output.Print(apps);
                return 0;
            case ["dataset", "export", .. var rest]:
                return DatasetExport.Run(paths, Option(rest, "--out") ?? $"suwwhisper-dataset-{now:yyyyMMdd}.jsonl", output);
            case ["dataset", "eval", .. var rest]:
                return await DatasetEval.Run(
                    paths,
                    Values(rest, "--stt"),
                    int.Parse(Option(rest, "--last") ?? "20", CultureInfo.InvariantCulture),
                    output
                );
            case ["dataset", "prune", "--all"]:
                return Prune(paths, DateTimeOffset.MaxValue, output);
            case ["dataset", "prune", "--older-than", var age] when age.EndsWith('d'):
                return Prune(paths, now.AddDays(-int.Parse(age[..^1], CultureInfo.InvariantCulture)), output);
            case ["-h"] or ["--help"] or ["help"]:
                output.Print(Usage);
                return 0;
            default:
                output.Fail(Usage);
                return 2;
        }
    }

    public static string Costs(AppPaths paths, DateTimeOffset now)
    {
        var config = Config(paths);
        var limits = new SpendLimits(config.Limits.DailyUsd, config.Limits.MonthlyUsd, config.Limits.WarnAt);
        return CostReport.Render(new CostLedger(paths.CostLog).Snapshot(), now, limits);
    }

    public static AppConfig Config(AppPaths paths) =>
        File.Exists(paths.ConfigFile) ? ConfigSource.Parse(File.ReadAllText(paths.ConfigFile)) : new AppConfig();

    private static int Prune(AppPaths paths, DateTimeOffset olderThan, ILogger output)
    {
        var removed = new DatasetStore(paths.DatasetFile, paths.AudioDir).Prune(olderThan);
        var line = $"Usunięto {removed} wpisów";
        output.Print(line);
        return 0;
    }

    private static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static List<string> Values(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index < 0 ? [] : [.. args.Skip(index + 1).TakeWhile(a => !a.StartsWith("--", StringComparison.Ordinal))];
    }
}
