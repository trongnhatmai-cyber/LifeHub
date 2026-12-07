using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LifeHub.BusinessLogicLayer.AI;

public sealed record AiChatPromptMessage(string Role, string Content);

public sealed record AiToolDeclaration(string Name, string Description, object ParametersSchema);

public sealed class AiConfigurationException : InvalidOperationException
{
    public AiConfigurationException(string message) : base(message) { }
}

public sealed class AiServiceException : Exception
{
    public int? StatusCode { get; }

    public AiServiceException(string message, int? statusCode = null, Exception? inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
    }
}

public interface IAiChatService
{
    Task<string> GenerateReplyAsync(string prompt);

    Task<string> GenerateReplyAsync(IReadOnlyList<AiChatPromptMessage> messages);

    Task<string> GenerateReplyAsync(
        IReadOnlyList<AiChatPromptMessage> messages,
        IReadOnlyList<AiToolDeclaration>? tools,
        Func<string, JsonElement, Task<object>>? executeToolAsync,
        CancellationToken cancellationToken = default);
}
