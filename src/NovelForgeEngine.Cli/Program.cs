using System.Text;
using Microsoft.Extensions.DependencyInjection;
using NovelForgeEngine.Cli.Configuration;
using NovelForgeEngine.Cli.Extensions;
using NovelForgeEngine.Cli.Services;

var (options, error) = CliArgumentParser.Parse(args);
if (error is not null || options is null)
{
    await Console.Error.WriteLineAsync($"Error: {error}");
    await Console.Error.WriteLineAsync();
    await Console.Error.WriteLineAsync(CliArgumentParser.UsageText);
    return 2;
}

if (options.ShowHelp)
{
    await Console.Out.WriteLineAsync(CliArgumentParser.UsageText);
    return 0;
}

var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.InputEncoding = utf8NoBom;
Console.OutputEncoding = utf8NoBom;

using var reader = new StreamReader(Console.OpenStandardInput(), utf8NoBom);
using var writer = new StreamWriter(Console.OpenStandardOutput(), utf8NoBom) { AutoFlush = true };

using var cts = new CancellationTokenSource();
void OnCancelKeyPress(object? _, ConsoleCancelEventArgs e)
{
    e.Cancel = true;
    cts.Cancel();
}

Console.CancelKeyPress += OnCancelKeyPress;
try
{
    await using var provider = new ServiceCollection()
        .AddNovelForgeCli(options)
        .BuildServiceProvider();

    if (options.PreloadDefaultModel)
        _ = provider.GetRequiredService<ModelPreloadRunner>().StartAsync(cts.Token);

    var server = provider.GetRequiredService<SidecarServer>();
    await server.RunAsync(reader, writer, cts.Token);
    return 0;
}
finally
{
    Console.CancelKeyPress -= OnCancelKeyPress;
}
