namespace Trysac.LlmFinops;

/// <summary>Exception thrown when a required text input is empty or whitespace.</summary>
public sealed class BlankInputException : LlmFinopsException
{
    /// <summary>Initializes a new instance of the <see cref="BlankInputException"/> class.</summary>
    public BlankInputException()
        : base("BLANK_INPUT", "input is blank")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="BlankInputException"/> class with a custom message.</summary>
    /// <param name="message">The error message.</param>
    public BlankInputException(string message)
        : base("BLANK_INPUT", message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="BlankInputException"/> class with a custom message and inner exception.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The underlying cause.</param>
    public BlankInputException(string message, Exception innerException)
        : base("BLANK_INPUT", message, innerException)
    {
    }
}
