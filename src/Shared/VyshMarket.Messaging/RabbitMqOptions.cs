namespace VyshMarket.Messaging;

public sealed class RabbitMqOptions
{
    public string Uri { get; set; } = "amqp://vyshmarket:change_me_for_local_dev@localhost:5672/";
}
