using Microsoft.Extensions.Logging.Console;

namespace Suwwhisper.Cli;

internal static partial class Terminal
{
    public static ILoggerFactory Create() =>
        LoggerFactory.Create(builder =>
            builder
                .AddConsole(options => options.FormatterName = PlainFormatter.Name)
                .AddConsoleFormatter<PlainFormatter, ConsoleFormatterOptions>()
        );

    [LoggerMessage(Level = LogLevel.Information, Message = "{Text}")]
    public static partial void Print(this ILogger logger, string text);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Text}")]
    public static partial void Fail(this ILogger logger, string text);
}
