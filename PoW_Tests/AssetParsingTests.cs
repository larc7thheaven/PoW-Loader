using System.Collections.Generic;
using Google.Apis.Sheets.v4.Data;
using PoW_Tool_SheetUtilities.Handler;
using Xunit;

namespace PoW_Tests
{
    public class AssetParsingTests
    {
        private static AssetVariableDefinition Def(AssetVariableType type, bool filterNoText = false)
        {
            return new AssetVariableDefinition { Name = type.ToString(), VariableType = type, IsScriptField_FilterNoText = filterNoText };
        }

        private static AssetEntry Entry(params AssetVariableDefinition[] defs)
        {
            return new AssetEntry(new List<AssetVariableDefinition>(defs));
        }

        private static SheetCellWithColor Cell(string value, string hex)
        {
            return new SheetCellWithColor(new CellData
            {
                UserEnteredValue = new ExtendedValue { StringValue = value },
                UserEnteredFormat = hex == null ? null : new CellFormat { BackgroundColor = ColorHelper.FromHex(hex) }
            });
        }

        [Theory]
        [InlineData(AssetVariableType.NoTranslate, 1)]
        [InlineData(AssetVariableType.MachineTL, 2)]
        [InlineData(AssetVariableType.Translate, 3)]
        public void ColumnCount_PerType(AssetVariableType type, int expected)
        {
            Assert.Equal(expected, AssetVariable.ColumnCount(type));
        }

        [Fact]
        public void PopulateBySheetRow_SplitsTheColumnsPerVariable()
        {
            AssetEntry entry = Entry(Def(AssetVariableType.NoTranslate), Def(AssetVariableType.Translate), Def(AssetVariableType.MachineTL));
            entry.PopulateBySheetRow(new List<object> { "id1", "Hello", "你好", "term", "Bye", "再见" });

            Assert.Equal("id1", entry.Variables[0].OriginalValue);
            Assert.Equal("id1", entry.Variables[0].Translation);

            Assert.Equal("Hello", entry.Variables[1].Translation);
            Assert.Equal("你好", entry.Variables[1].OriginalValue);
            Assert.Equal("term", entry.Variables[1].StandardizedTermLocator);

            Assert.Equal("Bye", entry.Variables[2].Translation);
            Assert.Equal("再见", entry.Variables[2].OriginalValue);
            Assert.Equal("再见", entry.Variables[2].StandardizedTermLocator);
        }

        [Fact]
        public void PopulateBySheetRow_ShortRowGivesEmptyCells()
        {
            // The Sheets API drops trailing empty cells
            AssetEntry entry = Entry(Def(AssetVariableType.NoTranslate), Def(AssetVariableType.Translate));
            entry.PopulateBySheetRow(new List<object> { "id1", "Hello" });

            Assert.Equal("Hello", entry.Variables[1].Translation);
            Assert.Equal("", entry.Variables[1].OriginalValue);
            Assert.Equal("", entry.Variables[1].StandardizedTermLocator);
        }

        [Fact]
        public void CellAt_ConvertsNonStringValues()
        {
            IList<object> row = new List<object> { 42L, null, "x" };
            Assert.Equal("42", AssetVariable.CellAt(row, 0));
            Assert.Equal("", AssetVariable.CellAt(row, 1));
            Assert.Equal("x", AssetVariable.CellAt(row, 2));
            Assert.Equal("", AssetVariable.CellAt(row, 3));
        }

        [Fact]
        public void IsFullyTranslated_RequiresAnAcceptedColourOnEveryTranslatedVariable()
        {
            AssetEntry entry = Entry(Def(AssetVariableType.NoTranslate), Def(AssetVariableType.Translate));
            List<Color> accepted = new List<Color> { AssetVariable.TranslatedColor };

            SheetCellWithColor[] translated = { Cell("id", null), Cell("Hi", "B6D7A8"), Cell("嗨", null), Cell("", null) };
            SheetCellWithColor[] machine = { Cell("id", null), Cell("Hi", "FFA800"), Cell("嗨", null), Cell("", null) };

            Assert.True(entry.IsFullyTranslated(translated, accepted));
            Assert.False(entry.IsFullyTranslated(machine, accepted));
        }

        [Fact]
        public void IsFullyTranslated_ShortRowIsNotTranslated()
        {
            AssetEntry entry = Entry(Def(AssetVariableType.NoTranslate), Def(AssetVariableType.Translate));
            Assert.False(entry.IsFullyTranslated(new[] { Cell("id", null) }, new List<Color> { AssetVariable.TranslatedColor }));
        }

        [Fact]
        public void IsFullyTranslated_FalseWithoutAnyRealTextVariable()
        {
            AssetEntry entry = Entry(Def(AssetVariableType.NoTranslate), Def(AssetVariableType.Translate, filterNoText: true));
            SheetCellWithColor[] row = { Cell("id", null), Cell("Hi", "B6D7A8"), Cell("嗨", null) };
            Assert.False(entry.IsFullyTranslated(row, new List<Color> { AssetVariable.TranslatedColor }));
        }

        [Fact]
        public void CalculateTranslationStats_CountsLinesAndWordsIntoTheMatchingBucket()
        {
            AssetEntry entry = Entry(Def(AssetVariableType.Translate));
            TranslationStatEntry translated = new TranslationStatEntry("Translated");
            translated.AcceptableColors.Add(AssetVariable.TranslatedColor);
            TranslationStatEntry other = new TranslationStatEntry("Other") { MatchAll = true };
            List<TranslationStatEntry> stats = new List<TranslationStatEntry> { translated, other };

            entry.CalculateTranslationStats(new[] { Cell("three little words", "B6D7A8") }, stats);
            entry.CalculateTranslationStats(new[] { Cell("odd colour", "123456") }, stats);
            entry.CalculateTranslationStats(new[] { Cell("unfilled", null) }, stats);
            entry.CalculateTranslationStats(new SheetCellWithColor[0], stats);

            Assert.Equal(1, translated.LineCount);
            Assert.Equal(3, translated.WordCount);
            Assert.Equal(1, other.LineCount);
            Assert.Equal(2, other.WordCount);
        }
    }
}
