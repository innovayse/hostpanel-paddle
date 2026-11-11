using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Which API keys may be used in which mode.</summary>
public sealed class PaddleApiKeysTests
{
    /// <summary>Only a sandbox key suits the sandbox and only a live key suits live, never the other way round.</summary>
    [Fact]
    public void Suits_AcceptsOnlyAKeyOfTheSameEnvironment()
    {
        Assert.True(PaddleApiKeys.Suits(PaddleMode.Sandbox, "pdl_sdbx_abc"));
        Assert.True(PaddleApiKeys.Suits(PaddleMode.Live, "pdl_live_abc"));
        Assert.False(PaddleApiKeys.Suits(PaddleMode.Sandbox, "pdl_live_abc"));
        Assert.False(PaddleApiKeys.Suits(PaddleMode.Live, "pdl_sdbx_abc"));
    }

    /// <summary>A key with no known prefix, with a wrongly cased prefix, or an empty one suits no mode.</summary>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData("some-other-key")]
    [InlineData("PDL_LIVE_abc")]
    [InlineData("")]
    public void Suits_RefusesAKeyWithoutTheRightPrefix(string key)
    {
        Assert.False(PaddleApiKeys.Suits(PaddleMode.Sandbox, key));
        Assert.False(PaddleApiKeys.Suits(PaddleMode.Live, key));
    }
}
