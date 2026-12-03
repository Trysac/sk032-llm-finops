namespace Trysac.LlmFinops;

/// <summary>Base exception for all LLM FinOps parsing, validation, and pricing errors.</summary>
public class LlmFinopsException : ArgumentException
{
    private const int MaxMessageLength = 200;

    /// <summary>Initializes a new instance of the <see cref="LlmFinopsException"/> class.</summary>
    public LlmFinopsException()
        : base("An LLM FinOps validation error occurred.")
    {
        Code = "FINOPS_ERROR";
    }

    /// <summary>Initializes a new instance of the <see cref="LlmFinopsException"/> class with a message.</summary>
    /// <param name="message">The error description.</param>
    public LlmFinopsException(string message)
        : base(TruncateMessage(message))
    {
        Code = "FINOPS_ERROR";
    }

    /// <summary>Initializes a new instance of the <see cref="LlmFinopsException"/> class with a message and cause.</summary>
    /// <param name="message">The error description.</param>
    /// <param name="innerException">The inner exception.</param>
    public LlmFinopsException(string message, Exception innerException)
        : base(TruncateMessage(message), innerException)
    {
        Code = "FINOPS_ERROR";
    }

    /// <summary>Initializes a new instance of the <see cref="LlmFinopsException"/> class with a machine-readable code and message.</summary>
    /// <param name="code">Stable machine-readable error code.</param>
    /// <param name="message">Human-readable error description.</param>
    public LlmFinopsException(string code, string message)
        : base(TruncateMessage(message))
    {
        ArgumentNullException.ThrowIfNull(code);
        Code = code;
    }

    /// <summary>Initializes a new instance of the <see cref="LlmFinopsException"/> class with a code, message, and inner exception.</summary>
    /// <param name="code">Stable machine-readable error code.</param>
    /// <param name="message">Human-readable error description.</param>
    /// <param name="innerException">The inner exception.</param>
    public LlmFinopsException(string code, string message, Exception innerException)
        : base(TruncateMessage(message), innerException)
    {
        ArgumentNullException.ThrowIfNull(code);
        Code = code;
    }

    /// <summary>Gets the stable machine-readable error code.</summary>
    public string Code { get; }

    private static string TruncateMessage(string? message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return "An LLM FinOps validation error occurred.";
        }

        return message.Length <= MaxMessageLength
            ? message
            : string.Concat(message.AsSpan(0, MaxMessageLength - 3), "...");
    }
}
