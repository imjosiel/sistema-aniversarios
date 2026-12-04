using Xunit;

// Cada fixture sobe PostgreSQL/RabbitMQ/Mailpit reais. Rodá-las em paralelo causou
// timeouts de conexão em máquinas limitadas; serializar não altera as asserções.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
