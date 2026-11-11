using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Which API keys may be used in which mode.</summary>
public class PaddleApiKeysTests
{
    /// <summary>A key of the same environment, or one with no known prefix, suits the mode.</summary>
    [Fact]
    public void Suits_AcceptsAKeyOfTheSameEnvironmentOrNoKnownPrefix()
    {
        Assert.True(PaddleApiKeys.Suits(PaddleMode.Sandbox, "pdl_sdbx_abc"));
        Assert.True(PaddleApiKeys.Suits(PaddleMode.Live, "pdl_live_abc"));
        Assert.True(PaddleApiKeys.Suits(PaddleMode.Live, "some-other-key"));
    }

    /// <summary>A key whose prefix names the other environment does not suit the mode.</summary>
    [Fact]
    public void Suits_RefusesAKeyOfTheOtherEnvironment()
    {
        Assert.False(PaddleApiKeys.Suits(PaddleMode.Sandbox, "pdl_live_abc"));
        Assert.False(PaddleApiKeys.Suits(PaddleMode.Live, "pdl_sdbx_abc"));
    }
}
