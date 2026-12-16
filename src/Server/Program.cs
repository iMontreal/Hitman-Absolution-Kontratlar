using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using HMA.ContractsServer.Controllers;
using HMA.ContractsServer.Models;
using HMA.ContractsServer.Services;

namespace HMA.ContractsServer;

public static class ServerHostBuilder
{
    public static WebApplication BuildApp(string[] args, string? dataDir = null, string? listenUrlOverride = null)
    {
        var store = new ContractsStore(dataDir);
        var listenUrl = listenUrlOverride ?? store.GetConfigSnapshot().ListenUrl;
        var reqLogPath = Path.Combine(store.DataDirectory, "requests.log");
        var reqLogLock = new object();

        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(o =>
        {
            o.SingleLine = true;
            o.TimestampFormat = "[HH:mm:ss] ";
        });
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);

        builder.WebHost.UseUrls(listenUrl);
        builder.WebHost.ConfigureKestrel(options =>
        {
            // HMA.exe puts large JSON payloads (targetsJson, restrictionsJson) inside GET query strings.
            options.Limits.MaxRequestLineSize = int.MaxValue;
            options.Limits.MaxRequestBufferSize = int.MaxValue;
        });

        builder.Services.AddSingleton(store);
        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(HitmanController).Assembly)
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.PropertyNamingPolicy = null;
                options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
                options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                options.JsonSerializerOptions.Converters.Add(new BooleanToStringConverter());
                options.JsonSerializerOptions.Converters.Add(new FloatToStringConverter());
                options.JsonSerializerOptions.Converters.Add(new IntegerToStringConverter());
                options.JsonSerializerOptions.Converters.Add(new Int64ToStringConverter());
            });

        var app = builder.Build();

        app.Use(async (context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments("/hm5"))
            {
                await next();
                return;
            }

            var originalBody = context.Response.Body;
            using var memStream = new MemoryStream();
            context.Response.Body = memStream;
            try
            {
                await next();
            }
            catch (Exception ex)
            {
                context.Response.Body = originalBody;
                lock (reqLogLock)
                {
                    File.AppendAllText(reqLogPath,
                        $"[{DateTime.Now:HH:mm:ss}] EX {context.Request.Method} {context.Request.Path}{context.Request.QueryString} -> {ex}\n",
                        Encoding.UTF8);
                }
                throw;
            }

            memStream.Position = 0;
            var respText = Encoding.UTF8.GetString(memStream.ToArray());
            memStream.Position = 0;
            await memStream.CopyToAsync(originalBody);
            context.Response.Body = originalBody;

            var preview = respText.Length > 400 ? respText[..400] + "..." : respText;
            var line = $"[{DateTime.Now:HH:mm:ss}] {context.Response.StatusCode} {context.Request.Method} {context.Request.Path}{context.Request.QueryString} => {preview}";
            Console.WriteLine(line);
            lock (reqLogLock)
            {
                File.AppendAllText(reqLogPath, line + "\n", Encoding.UTF8);
            }
        });

        app.MapControllers();
        return app;
    }
}

public partial class Program
{
    public static void Main(string[] args)
    {
        string? dataDir = null;
        string? url = null;
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--data-dir") dataDir = args[i + 1];
            if (args[i] == "--url") url = args[i + 1];
        }

        var app = ServerHostBuilder.BuildApp(args, dataDir, url);
        var store = app.Services.GetRequiredService<ContractsStore>();
        var cfg = store.GetConfigSnapshot();
        Console.WriteLine($"HMA.ContractsServer listening on {url ?? cfg.ListenUrl}");
        Console.WriteLine($"Data directory: {store.DataDirectory}");
        app.Run();
    }
}
