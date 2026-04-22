using RabbitMQ.Client;
using StackExchange.Redis;
using Valuator.Services;

namespace Valuator;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var redis = ConnectionMultiplexer.Connect("valuator-redis:6379");
        builder.Services.AddSingleton<IConnectionMultiplexer>(redis);

        var rabbitFactory = new ConnectionFactory { HostName = "valuator-rabbitmq" };
        var rabbitConnection = await rabbitFactory.CreateConnectionAsync();
        builder.Services.AddSingleton<IConnection>(rabbitConnection);

        builder.Services.AddScoped<RedisValutorService>();


        builder.Services.AddRazorPages(options =>
        {
            options.Conventions.ConfigureFilter(new Microsoft.AspNetCore.Mvc.IgnoreAntiforgeryTokenAttribute());
        });
        
        var app = builder.Build();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error");
        }

        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthorization();
        app.MapRazorPages();

        app.Run();
    }
}
