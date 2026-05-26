using RabbitMQ.Client;
using StackExchange.Redis;
using Valuator.Services;
using Valuator.Hubs;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Valuator;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddSingleton<RedisValutorService>();

        var rabbitFactory = new ConnectionFactory 
        { 
            HostName = "valuator-rabbitmq",
            UserName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "guest",
            Password = Environment.GetEnvironmentVariable("RABBITMQ_PASS") ?? "guest"
        };
        var rabbitConnection = await rabbitFactory.CreateConnectionAsync();
        builder.Services.AddSingleton<IConnection>(rabbitConnection);

        builder.Services.AddSignalR();
        builder.Services.AddHostedService<RankCalculatedConsumer>();

        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/Login";
            });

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
        
        app.UseAuthentication();
        app.UseAuthorization();
        
        app.MapRazorPages();
        app.MapHub<ResultHub>("/resultHub");

        app.Run();
    }
}