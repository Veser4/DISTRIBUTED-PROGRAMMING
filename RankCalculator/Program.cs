using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using StackExchange.Redis;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RankCalculator;

public record RankCalculatedEvent(string Id, double Rank);

class Program
{
    private const string ExchangeName = "calculate.events";
    private const string QueueName = "valuator.calculating.rank";
    private const string RankCalculatedExchange = "rank.calculated";

    public static async Task Main(string[] args)
    {       
        var mainUrl = Environment.GetEnvironmentVariable("DB_MAIN");
        var mainRedis = await ConnectionMultiplexer.ConnectAsync(mainUrl);
        var mainDb = mainRedis.GetDatabase();

        var shardConnections = new Dictionary<string, IConnectionMultiplexer>();
        foreach (var r in new[] { "RU", "EU", "ASIA" })
        {
            var url = Environment.GetEnvironmentVariable($"DB_{r}");
            if (!string.IsNullOrEmpty(url))
            {
                shardConnections[r] = await ConnectionMultiplexer.ConnectAsync(url);
            }
        }

        var factory = new ConnectionFactory 
        { 
            HostName = "valuator-rabbitmq",
            UserName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "guest",
            Password = Environment.GetEnvironmentVariable("RABBITMQ_PASS") ?? "guest"
        };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.ExchangeDeclareAsync(exchange: ExchangeName, type: ExchangeType.Fanout, durable: true);
        await channel.QueueDeclareAsync(queue: QueueName, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(queue: QueueName, exchange: ExchangeName, routingKey: "");
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                string id = Encoding.UTF8.GetString(eventArgs.Body.ToArray());

                string shardKey = (await mainDb.StringGetAsync($"SHARD-{id}")).ToString();
                Console.WriteLine($"LOOKUP: {id}, {shardKey}");

                if (!string.IsNullOrEmpty(shardKey) && shardConnections.TryGetValue(shardKey, out var regionalRedis))
                {
                    var db = regionalRedis.GetDatabase();
                    string textKey = $"TEXT-{id}";
                    string? text = await db.StringGetAsync(textKey);

                    if (!string.IsNullOrEmpty(text))
                    {
                        TimeSpan interval = TimeSpan.FromSeconds(new Random().Next(3, 5));
                        Console.WriteLine($"Waiting {interval} for task {id}...");
                        await Task.Delay(interval);

                        double rank = CalculateRank(text);
                        string rankKey = $"RANK-{id}";
                        await db.StringSetAsync(rankKey, rank.ToString());

                        var rankEvent = new RankCalculatedEvent(id, rank);
                        var rankEventJson = JsonSerializer.Serialize(rankEvent);

                        await channel.BasicPublishAsync(
                            exchange: RankCalculatedExchange, 
                            routingKey: "", 
                            body: Encoding.UTF8.GetBytes(rankEventJson));
                    }
                }

                await channel.BasicAckAsync(eventArgs.DeliveryTag, false);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing message: {ex.Message}");
                await channel.BasicNackAsync(eventArgs.DeliveryTag, false, requeue: true);
            }
        };

        await channel.BasicConsumeAsync(queue: QueueName, autoAck: false, consumer: consumer);

        await Task.Delay(Timeout.Infinite);
    }

    private static double CalculateRank(string text)
    {
        if (string.IsNullOrEmpty(text))
            return 0.0;

        double nonLetters = text.Count(c => !char.IsLetter(c));
        return (double)nonLetters / text.Length;
    }
}