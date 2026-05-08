using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Valuator.Hubs;
using Valuator.Pages;

namespace Valuator.Services;

public record RankCalculatedEventInfo(string Id, double Rank);

public class RankCalculatedConsumer : BackgroundService
{
    private readonly IConnection _rabbitConnection;
    private readonly IHubContext<ResultHub> _hubContext;

    public RankCalculatedConsumer(IConnection rabbitConnection, IHubContext<ResultHub> hubContext)
    {
        _rabbitConnection = rabbitConnection;
        _hubContext = hubContext;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var channel = await _rabbitConnection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.ExchangeDeclareAsync("rank.calculated", ExchangeType.Fanout, durable: true, cancellationToken: stoppingToken);
        
        var queueDeclareResult = await channel.QueueDeclareAsync("", exclusive: true, autoDelete: true, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(queueDeclareResult.QueueName, "rank.calculated", "", cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (model, ea) =>
        {
            var body = ea.Body.ToArray();
            var json = Encoding.UTF8.GetString(body);
            var data = JsonSerializer.Deserialize<RankCalculatedEventInfo>(json);
            
            if (data != null)
            {
                await _hubContext.Clients.All.SendAsync("ReceiveRank", data.Id, data.Rank, cancellationToken: stoppingToken);
            }
            await channel.BasicAckAsync(ea.DeliveryTag, false, cancellationToken: stoppingToken);
        };

        await channel.BasicConsumeAsync(queueDeclareResult.QueueName, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
        
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}