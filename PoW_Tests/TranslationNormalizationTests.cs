using PoW_Tool_SheetUtilities.MachineTranslator;
using Xunit;

namespace PoW_Tests
{
    public class TranslationNormalizationTests
    {
        [Theory]
        [InlineData("It&#39;s &quot;fine&quot;", "It's \"fine\"")]
        [InlineData("{Name_1} waves.", "{name_1} waves.")]
        [InlineData("{name_1}{friend_2} arrives", "{friend_2} {name_1} arrives")]
        [InlineData("{name_1}{senior} bows", "{senior} {name_1} bows")]
        [InlineData("{name_1}{address_3}", "{address_3} {name_1}")]
        [InlineData("say \\ \"hi\\ \" now", "say \\\"hi\\\"now")]
        [InlineData("plain text", "plain text")]
        public void NormalizeTranslation(string input, string expected)
        {
            Assert.Equal(expected, TranslationManager.NormalizeTranslation(input));
        }
    }
}
