using System;
using Google.Apis.Sheets.v4.Data;
using PoW_Tool_SheetUtilities.Handler;
using Xunit;

namespace PoW_Tests
{
    public class ColorHelperTests
    {
        [Theory]
        [InlineData("B6D7A8")]
        [InlineData("#C9DAF8")]
        [InlineData("000000")]
        [InlineData("FFFFFF")]
        public void FromHex_ToHex_RoundTrips(string hex)
        {
            Assert.Equal("#" + hex.TrimStart('#'), ColorHelper.ToHex(ColorHelper.FromHex(hex)));
        }

        [Fact]
        public void FromHex_UsesFloatDivision()
        {
            // 0xB6 / 255 as integer division would be 0
            Color c = ColorHelper.FromHex("B6D7A8");
            Assert.InRange(c.Red.Value, 0.71f, 0.72f);
        }

        [Theory]
        [InlineData("")]
        [InlineData("FFF")]
        [InlineData(null)]
        public void FromHex_RejectsMalformedInput(string hex)
        {
            Assert.Throws<FormatException>(() => ColorHelper.FromHex(hex));
        }

        [Fact]
        public void IsSameColor_ComparesQuantizedChannels()
        {
            Color a = new Color { Red = 0.7137f, Green = 0.8431f, Blue = 0.6588f };
            Color b = ColorHelper.FromHex("B6D7A8");
            Assert.True(ColorHelper.IsSameColor(a, b));
            Assert.False(ColorHelper.IsSameColor(a, ColorHelper.FromHex("B6D7A9")));
        }

        [Fact]
        public void IsSameColor_NullOnlyMatchesNull()
        {
            Assert.True(ColorHelper.IsSameColor(null, null));
            Assert.False(ColorHelper.IsSameColor(null, ColorHelper.FromHex("000000")));
        }

        [Fact]
        public void MissingChannelsCountAsZero()
        {
            // The API omits channels that are 0
            Assert.True(ColorHelper.IsSameColor(new Color { Red = 1f }, ColorHelper.FromHex("FF0000")));
        }

        [Fact]
        public void IsUnfilled_ForNullAndWhite()
        {
            Assert.True(ColorHelper.IsUnfilled(null));
            Assert.True(ColorHelper.IsUnfilled(ColorHelper.FromHex("FFFFFF")));
            Assert.False(ColorHelper.IsUnfilled(ColorHelper.FromHex("FEFFFF")));
            Assert.Equal("no fill", ColorHelper.ToHex(null));
        }
    }
}
