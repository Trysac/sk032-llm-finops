using Xunit;

namespace Trysac.LlmFinops.Tests;

/// <summary>Unit tests for <see cref="Text"/> and <see cref="LlmFinopsException"/>.</summary>
public class TextTests
{
    [Theory]
    [InlineData("  Hello World ", "hello world")]
    [InlineData("ABC", "abc")]
    [InlineData("\tx\n", "x")]
    public void TrimsAndLowercases(string input, string want)
    {
        Assert.Equal(want, Text.Normalize(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void RejectsBlankInput(string input)
    {
        var error = Assert.Throws<BlankInputException>(() => Text.Normalize(input));
        Assert.Equal("input is blank", error.Message);
        Assert.Equal("BLANK_INPUT", error.Code);
    }

    [Fact]
    public void RejectsNullAndOversizedInput()
    {
        Assert.Throws<ArgumentNullException>(() => Text.Normalize(null!));
        var huge = new string('a', Text.MaxIdentifierLength + 1);
        var ex = Assert.Throws<LlmFinopsException>(() => Text.Normalize(huge));
        Assert.Equal("INPUT_TOO_LARGE", ex.Code);
    }

    [Fact]
    public void ExceptionsKeepCodeMessageAndInnerException()
    {
        var cause = new InvalidOperationException("cause");
        Assert.Equal("custom", new BlankInputException("custom").Message);
        Assert.Same(cause, new BlankInputException("custom", cause).InnerException);

        var defaultEx = new LlmFinopsException();
        Assert.Equal("FINOPS_ERROR", defaultEx.Code);
        Assert.Equal("FINOPS_ERROR", new LlmFinopsException("msg").Code);
        Assert.Same(cause, new LlmFinopsException("msg", cause).InnerException);
        Assert.Same(cause, new LlmFinopsException("CODE_1", "msg", cause).InnerException);

        var longMsg = new string('x', 250);
        var truncated = new LlmFinopsException("CODE_2", longMsg);
        Assert.True(truncated.Message.Length <= 200);
    }
}
