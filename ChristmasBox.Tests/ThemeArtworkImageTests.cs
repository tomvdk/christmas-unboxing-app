using ChristmasBox.Controls;

namespace ChristmasBox.Tests;

public sealed class ThemeArtworkImageTests
{
    [Fact]
    public void LandscapeTranslationHandlesRoundedPositiveLowerBound()
    {
        var renderedWidth = MathF.BitDecrement(1000f);

        Assert.True(1000 - renderedWidth > 0);
        Assert.Equal(0, ThemeArtworkImage.CalculateLandscapeTranslation(1000, renderedWidth));
    }

    [Theory]
    [InlineData(1000, 1000f, 0f)]
    [InlineData(1000, 1200f, -100f)]
    public void LandscapeTranslationPreservesNormalCrop(int width, float renderedWidth, float expected)
    {
        Assert.Equal(expected, ThemeArtworkImage.CalculateLandscapeTranslation(width, renderedWidth));
    }
}
