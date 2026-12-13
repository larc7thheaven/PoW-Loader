using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using System;
using System.Collections.Generic;

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PoW_Tool_SheetUtilities.Handler
{
    public enum AssetVariableType
    {
        Translate,
        MachineTL,
        NoTranslate,
    }

    public class AssetVariableDefinition
    {
        public string Name;
        public AssetVariableType VariableType;
        public bool AutoML = true;
        public bool IsScriptField_FilterNoText = false;

        public override string ToString()
        {
            return "(AssetVariableDefinition) " + Name + " [" + VariableType.ToString() + "]";
        }
    }

    public class SheetCellWithColor
    {
        public string Value = "";
        public Color Color = null;

        public SheetCellWithColor(CellData cell)
        {
            if (cell.UserEnteredValue != null)
            {
                Value = cell.UserEnteredValue.StringValue;
            }
            //UserEnteredFormat is null when a cell inherits its fill from the row or column default,
            //so fall back to the effective format instead of treating the cell as colorless
            if (cell.UserEnteredFormat != null && cell.UserEnteredFormat.BackgroundColor != null)
            {
                Color = cell.UserEnteredFormat.BackgroundColor;
            }
            else if (cell.EffectiveFormat != null)
            {
                Color = cell.EffectiveFormat.BackgroundColor;
            }
        }
    }

    public class ColorHelper
    {
        //The API hands out floats, so compare colors quantized to the 0-255 channels the sheet UI actually uses
        private static int ToChannel(float? value)
        {
            if (value == null)
            {
                return 0;
            }

            int channel = (int)Math.Round(value.Value * 255.0, MidpointRounding.AwayFromZero);
            return channel < 0 ? 0 : (channel > 255 ? 255 : channel);
        }

        public static bool IsSameColor(Color a, Color b)
        {
            if (a == null || b == null)
            {
                return a == null && b == null;
            }

            return ToChannel(a.Red) == ToChannel(b.Red)
                && ToChannel(a.Green) == ToChannel(b.Green)
                && ToChannel(a.Blue) == ToChannel(b.Blue);
        }

        //An unfilled cell is either colorless or plain white and is never a marked line
        public static bool IsUnfilled(Color color)
        {
            return color == null || (ToChannel(color.Red) == 255 && ToChannel(color.Green) == 255 && ToChannel(color.Blue) == 255);
        }

        public static string ToHex(Color color)
        {
            if (color == null)
            {
                return "no fill";
            }

            return string.Format("#{0:X2}{1:X2}{2:X2}", ToChannel(color.Red), ToChannel(color.Green), ToChannel(color.Blue));
        }

        //"B6D7A8" -> Color. Divides by 255.0f on purpose: 0xB6 / 255 is integer division and collapses to 0
        public static Color FromHex(string hex)
        {
            if (hex != null && hex.StartsWith("#"))
            {
                hex = hex.Substring(1);
            }
            if (hex == null || hex.Length != 6)
            {
                throw new FormatException("Expected a colour as RRGGBB, got \"" + hex + "\"");
            }

            return new Color()
            {
                Alpha = 1.0f,
                Red = Convert.ToInt32(hex.Substring(0, 2), 16) / 255.0f,
                Green = Convert.ToInt32(hex.Substring(2, 2), 16) / 255.0f,
                Blue = Convert.ToInt32(hex.Substring(4, 2), 16) / 255.0f,
            };
        }
    }

    public class AssetVariable
    {
	    //Hex values match the Legend tab of the spreadsheets
	    public static Color NeedsCheckColor = ColorHelper.FromHex("CCCC05");

        public static Color MTLColor = ColorHelper.FromHex("FFA800");

        public static Color StandardizedTermColor = ColorHelper.FromHex("EAD1DC");

        public static Color DoNotTouchColor = ColorHelper.FromHex("999999");

        public static Color TranslatedColor = ColorHelper.FromHex("B6D7A8");

        public static Color ProofReadColor = ColorHelper.FromHex("C9DAF8");

        public AssetVariableDefinition Definition;

        public string NewOriginalValue;
        public string NewStandardizedTermLocator;

        public string Translation;
        public string OriginalValue;
        public string StandardizedTermLocator;

        public AssetVariable(AssetVariableDefinition varDef)
        {
            Definition = varDef;
        }

        /// <summary>
        /// Number of spreadsheet columns a variable of the given kind occupies:
        /// NoTranslate = Original; MachineTL = Translation, Original; Translate = Translation, Original, Standardized Term Locator.
        /// </summary>
        public static int ColumnCount(AssetVariableType type)
        {
            switch (type)
            {
                case AssetVariableType.NoTranslate: return 1;
                case AssetVariableType.MachineTL: return 2;
                default: return 3;
            }
        }

        public int ColumnCount()
        {
            return ColumnCount(Definition.VariableType);
        }

        internal static string CellAt(IList<object> row, int columnIndex)
        {
            //The API can hand out numbers (or null) as well as strings, a cast would throw for those
            return columnIndex < row.Count ? row[columnIndex]?.ToString() ?? "" : "";
        }

        public void ParseSheetData(IList<object> row, ref int columnIndex)
        {
            int start = columnIndex;
            columnIndex += ColumnCount();

            switch (Definition.VariableType)
            {
                case AssetVariableType.NoTranslate:
                    OriginalValue = CellAt(row, start);
                    Translation = OriginalValue;
                    StandardizedTermLocator = OriginalValue;
                    break;

                case AssetVariableType.MachineTL:
                    Translation = CellAt(row, start);
                    OriginalValue = CellAt(row, start + 1);
                    StandardizedTermLocator = OriginalValue;
                    break;

                default:
                    Translation = CellAt(row, start);
                    OriginalValue = CellAt(row, start + 1);
                    StandardizedTermLocator = CellAt(row, start + 2);
                    break;
            }
        }

        public void SetNewOriginal(string value)
        {
            NewOriginalValue = value;
            NewStandardizedTermLocator = StandardizedTermManager.GetInstance().GetTermLocatorText(NewOriginalValue);
        }

        private static readonly Regex cjkCharRegex = new Regex(@"\p{IsCJKUnifiedIdeographs}");

        private static bool IsChineseCharacter(char c)
        {
            return cjkCharRegex.IsMatch(c.ToString());
        }

        private static bool IsStringContainsChineseCharacters(string s)
        {
            return s.Any(c => IsChineseCharacter(c));
        }

        private static CellData TextCell(string value)
        {
            return new CellData() { UserEnteredValue = new ExtendedValue() { StringValue = value } };
        }

        private static CellData TextCell(string value, Color backgroundColor)
        {
            CellData cell = TextCell(value);
            cell.UserEnteredFormat = new CellFormat() { BackgroundColor = backgroundColor };
            return cell;
        }

        /// <summary>
        /// Builds a request that writes <paramref name="cells"/> into one row, starting at <paramref name="column"/>.
        /// </summary>
        private static Request UpdateCellsRequest(int row, int column, List<CellData> cells, string fields)
        {
            return new Request()
            {
                UpdateCells = new UpdateCellsRequest
                {
                    Range = new GridRange()
                    {
                        SheetId = 0,
                        StartRowIndex = row,
                        EndRowIndex = row + 1,
                        StartColumnIndex = column,
                        EndColumnIndex = column + cells.Count
                    },
                    Rows = new List<RowData> { new RowData() { Values = cells } },
                    Fields = fields
                }
            };
        }

        public List<Request> GenerateUpdateRequests(int row, ref int columnIndex, ITranslationSource translations)
        {
            int start = columnIndex;
            columnIndex += ColumnCount();

            List<Request> updateRequests = new List<Request>();
            if (Definition.VariableType == AssetVariableType.NoTranslate)
            {
                //Simple variable. We just compare and update if needed
                if (OriginalValue != NewOriginalValue)
                {
                    updateRequests.Add(UpdateCellsRequest(row, start, new List<CellData> { TextCell(NewOriginalValue) }, "userEnteredValue"));
                    OriginalValue = NewOriginalValue;
                }
            }
            else if (Definition.VariableType == AssetVariableType.MachineTL)
            {
                if (OriginalValue != NewOriginalValue)
                {
                    //We get a new ML Translation and update the translation and the original
                    Translation = translations.MachineTranslate(NewOriginalValue, NewStandardizedTermLocator);
                    updateRequests.Add(UpdateCellsRequest(row, start, new List<CellData> { TextCell(Translation), TextCell(NewOriginalValue) }, "userEnteredValue"));
                }
            }
            else
            {
                //A variable we translate. We check if original changed.
                bool MLTranslationAdded = false;
                if (!string.IsNullOrEmpty(NewOriginalValue) && string.IsNullOrEmpty(Translation))
                {
                    MLTranslationAdded = true;
                    Translation = Definition.AutoML ? translations.MachineTranslate(NewOriginalValue, NewStandardizedTermLocator) : OriginalValue;
                }

                if (OriginalValue != NewOriginalValue || MLTranslationAdded)
                {
                    //We want to first mark the translation as needing to be rechecked
                    Color fColor = NeedsCheckColor;

                    if (string.IsNullOrEmpty(Translation) || Translation == "0")
                    {
                        fColor = TranslatedColor;
                    }
                    else if (MLTranslationAdded)
                    {
                        fColor = MTLColor;
                    }

                    if (Definition.IsScriptField_FilterNoText)
                    {
                        Translation = NewOriginalValue;
                        fColor = IsStringContainsChineseCharacters(NewOriginalValue) ? NeedsCheckColor : TranslatedColor;
                    }

                    //We check if there is a known translation for the new text (happens if they shuffle ids), if yes we update the translation
                    string knownTranslation = translations.GetKnownTranslation(NewOriginalValue);
                    if (knownTranslation != null)
                    {
                        Console.ForegroundColor = ConsoleColor.Blue;
                        Console.WriteLine("Found known translation for \"" + NewOriginalValue + "\" => \"" + knownTranslation + "\" (Did the ids change?)");
                        Console.ForegroundColor = ConsoleColor.White;
                        Translation = knownTranslation;
                    }

                    updateRequests.Add(UpdateCellsRequest(row, start, new List<CellData> { TextCell(Translation, fColor) }, "userEnteredValue,userEnteredFormat"));

                    //We update OriginalValue
                    OriginalValue = NewOriginalValue;
                    updateRequests.Add(UpdateCellsRequest(row, start + 1, new List<CellData> { TextCell(OriginalValue) }, "userEnteredValue"));
                }

                //Checking Standardized Term Locator.
                if (NewStandardizedTermLocator != StandardizedTermLocator)
                {
                    updateRequests.Add(UpdateCellsRequest(row, start + 2, new List<CellData> { TextCell(NewStandardizedTermLocator) }, "userEnteredValue"));
                }
            }

            return updateRequests;
        }

        public List<CellData> GenerateAppendCellData(ITranslationSource translations)
        {
            if (Definition.VariableType == AssetVariableType.NoTranslate)
            {
                return new List<CellData>() { TextCell(NewOriginalValue, DoNotTouchColor) };
            }
            else if (Definition.VariableType == AssetVariableType.MachineTL)
            {
                Translation = translations.MachineTranslate(NewOriginalValue, NewStandardizedTermLocator);
                return new List<CellData>() { TextCell(Translation, DoNotTouchColor), TextCell(NewOriginalValue, DoNotTouchColor) };
            }
            else
            {
                Translation = Definition.AutoML ? translations.MachineTranslate(NewOriginalValue, NewStandardizedTermLocator) : OriginalValue;

                Color fColor = MTLColor;
                if (string.IsNullOrEmpty(Translation) || Translation == "0" || (Definition.IsScriptField_FilterNoText && !IsStringContainsChineseCharacters(NewOriginalValue)))
                {
                    fColor = TranslatedColor;
                }

                return new List<CellData>()
                {
                    TextCell(Translation, fColor),
                    TextCell(NewOriginalValue),
                    TextCell(NewStandardizedTermLocator, StandardizedTermColor)
                };
            }
        }

        public void AppendToFile(StreamWriter sw)
        {
            sw.Write(Definition.VariableType == AssetVariableType.Translate ? Translation : OriginalValue);
        }

        private int _GetWordCount(string text)
        {
            int wordCount = 0, index = 0;

            // skip whitespace until first word
            while (index < text.Length && char.IsWhiteSpace(text[index]))
                index++;

            while (index < text.Length)
            {
                // check if current char is part of a word
                while (index < text.Length && !char.IsWhiteSpace(text[index]))
                    index++;

                wordCount++;

                // skip whitespace until next word
                while (index < text.Length && char.IsWhiteSpace(text[index]))
                    index++;
            }

            return wordCount;
        }

        public bool IsTranslated(SheetCellWithColor[] rowRaw, ref int columnIndex, List<Color> acceptableColors)
        {
            int start = columnIndex;
            columnIndex += ColumnCount();

            if (Definition.VariableType != AssetVariableType.Translate)
                return true;

            //The API leaves out trailing empty cells, so a short row has no translation here
            if (start >= rowRaw.Length)
                return false;

            Color colorOfEntry = rowRaw[start].Color;
            foreach (var color in acceptableColors)
            {
                if (ColorHelper.IsSameColor(color, colorOfEntry))
                    return true;
            }

            return false;
        }

        public void CalculateTranslationStats(SheetCellWithColor[] rowRaw, ref int columnIndex, List<TranslationStatEntry> stats)
        {
            int start = columnIndex;
            columnIndex += ColumnCount();

            if (Definition.VariableType != AssetVariableType.Translate || start >= rowRaw.Length)
                return;

            Color colorOfEntry = rowRaw[start].Color;
            string value = rowRaw[start].Value; //Translation
            if (string.IsNullOrWhiteSpace(value) || value == "0" || ColorHelper.IsUnfilled(colorOfEntry))
            {
                return;
            }

            for (int i = 0; i < stats.Count; i++)
            {
                //MatchAll has to be tested outside of the color list: the catch all bucket has none,
                //so testing it inside the loop meant unknown colors were counted nowhere at all
                if (stats[i].MatchAll || stats[i].Matches(colorOfEntry))
                {
                    stats[i].LineCount += 1;
                    stats[i].WordCount += _GetWordCount(value);
                    stats[i].NoteColor(colorOfEntry);
                    break;
                }
            }
        }

        public void PopulateKnownTranslations()
        {
            KnownTranslationHandler.GetInstance().AddTranslation(OriginalValue, Translation);
        }
    }

    public class AssetEntry
    {
        public List<AssetVariableDefinition> VariableDefinitions;
        public AssetVariable[] Variables;
        public int Row = -1;

        public bool FoundInGameData = false;

        public AssetEntry()
        {
        }

        public AssetEntry(List<AssetVariableDefinition> variableDefinitions)
        {
            VariableDefinitions = variableDefinitions;
            Variables = new AssetVariable[VariableDefinitions.Count];
            for (int i = 0; i < VariableDefinitions.Count; i++)
            {
                AssetVariableDefinition varDef = VariableDefinitions[i];
                Variables[i] = new AssetVariable(varDef);
            }
        }

        public void PopulateBySheetRow(IList<object> row)
        {
            int columnIndex = 0;
            for (int i = 0; i < VariableDefinitions.Count; i++)
                Variables[i].ParseSheetData(row, ref columnIndex);
        }

        public void PopulateByGameAssetRow(string[] row)
        {
            FoundInGameData = true;
            int columnIndex = 0;
            for (int i = 0; i < VariableDefinitions.Count; i++)
                Variables[i].SetNewOriginal(row[columnIndex++]);
        }

        /// <summary>
        /// Compares the values set by PopulateByGameAssetRow with the sheet, machine translates new or changed
        /// texts (updating this entry's translations) and returns the Sheets requests that write the changes.
        /// </summary>
        public List<Request> TranslateAndBuildUpdateRequests(ITranslationSource translations)
        {
            List<Request> requests = new List<Request>();
            if (Row >= 1)
            {
                int columnIndex = 0;
                for (int i = 0; i < VariableDefinitions.Count; i++)
                {
                    List<Request> newReuests = Variables[i].GenerateUpdateRequests(Row, ref columnIndex, translations);
                    foreach (Request req in newReuests)
                    {
                        requests.Add(req);
                    }
                }
            }
            else
            {
                List<CellData> cellData = new List<CellData>();
                for (int i = 0; i < VariableDefinitions.Count; i++)
                {
                    List<CellData> newCellData = Variables[i].GenerateAppendCellData(translations);
                    foreach (CellData cd in newCellData)
                    {
                        cellData.Add(cd);
                    }
                }

                Request appendRequest = new Request();
                appendRequest.AppendCells = new AppendCellsRequest()
                {
                    Rows = new List<RowData>()
                    {
                        new RowData()
                        {
                            Values = cellData
                        }
                    },
                    SheetId = 0,
                    Fields = "userEnteredValue,userEnteredFormat"
                };
                requests.Add(appendRequest);
            }

            return requests;
        }

        public void AppendToFile(StreamWriter sw)
        {
            for (int i = 0; i < VariableDefinitions.Count; i++)
            {
                if (i > 0)
                {
                    sw.Write('\t');
                }
                Variables[i].AppendToFile(sw);
            }

            sw.Write('\r');
            sw.Write('\n');
        }

        public void AppendToCSV(StreamWriter sw, SheetCellWithColor[] rowRaw, List<Color> acceptableColors)
        {
	        int columnIndex = 0;
	        for (int i = 0; i < VariableDefinitions.Count; i++)
	        {
                if (Variables[i].IsTranslated(rowRaw, ref columnIndex, acceptableColors))
                {
			        if (VariableDefinitions[i].VariableType == AssetVariableType.Translate && !VariableDefinitions[i].IsScriptField_FilterNoText)
			        {
				        sw.Write(Variables[i].Translation);
				        sw.Write('\t');
				        sw.Write(Variables[i].OriginalValue);
				        sw.Write('\n');
			        }
                }
	        }
        }

        public void CalculateTranslationStats(SheetCellWithColor[] rowRaw, List<TranslationStatEntry> stats)
        {
            int columnIndex = 0;
            for (int i = 0; i < Variables.Length; i++)
            {
                Variables[i].CalculateTranslationStats(rowRaw, ref columnIndex, stats);
            }
        }

        public bool IsFullyTranslated(SheetCellWithColor[] rowRaw, List<Color> acceptableColors)
        {
	        int columnIndex = 0;
	        bool hasATranslatedLine = false;
	        for (int i = 0; i < Variables.Length; i++)
	        {
		        if (!Variables[i].IsTranslated(rowRaw, ref columnIndex, acceptableColors))
		        {
			        return false;
		        }

                if (Variables[i].Definition.VariableType == AssetVariableType.Translate && !Variables[i].Definition.IsScriptField_FilterNoText)
					hasATranslatedLine = true;
	        }

	        return hasATranslatedLine;
        }

        internal void PopulateKnownTranslations()
        {
            for (int i = 0; i < Variables.Length; i++)
            {
                Variables[i].PopulateKnownTranslations();
            }
        }
    }

    public class AssetHandler
    {
        public List<AssetVariableDefinition> VariableDefinitions = new List<AssetVariableDefinition>();
        public string SheetId;
        public string AssetName;
        public string SheetRange;
        public string FilePathWithoutExtension;
        public string OutputExtension;

        public static bool IsValidJson(string strInput)
        {
            if (string.IsNullOrWhiteSpace(strInput)) { return false; }
            strInput = strInput.Trim();
            if ((strInput.StartsWith("{") && strInput.EndsWith("}")) || //For object
                (strInput.StartsWith("[") && strInput.EndsWith("]"))) //For array
            {
                try
                {
                    var obj = JToken.Parse(strInput);
                    return true;
                }
                catch (JsonReaderException jex)
                {
                    //Exception in parsing json
                    Console.WriteLine(jex.Message);
                    return false;
                }
                catch (Exception ex) //some other exception
                {
                    Console.WriteLine(ex.ToString());
                    return false;
                }
            }
            else
            {
                return false;
            }
        }

        public virtual void BuildGameDataFromSheet(string outRootPath)
        {
            string outFilePath = outRootPath + Path.DirectorySeparatorChar + FilePathWithoutExtension + OutputExtension;
            Console.WriteLine("Getting " + AssetName + " Spreadsheet content");

            IList<IList<object>> values = FetchSheetValues();

            //Clearing Asset File
            string outDirectory = Path.GetDirectoryName(outFilePath);
            if (!Directory.Exists(outDirectory))
            {
                Directory.CreateDirectory(outDirectory);
            }

            //Getting all Sheet entries and dumping them into output text asset in right format
            Console.WriteLine("Extracting to " + FilePathWithoutExtension + OutputExtension);
            using (StreamWriter sw = File.CreateText(outFilePath))
            {
                if (values != null && values.Count > 0)
                {
                    foreach (var row in values)
                    {
                        AssetEntry thisEntry = new AssetEntry(VariableDefinitions);
                        thisEntry.PopulateBySheetRow(row);
                        thisEntry.AppendToFile(sw);
                    }
                }

            }
        }

        /// <summary>Whether ExportTranslatedLinesToCSV can export this asset.</summary>
        public virtual bool SupportsCsvExport => true;

        public virtual void ExportTranslatedLinesToCSV(string outPath, List<Color> acceptableColors)
        {
	        string outFilePath = outPath + Path.DirectorySeparatorChar + FilePathWithoutExtension + ".csv";
	        Console.WriteLine("Getting " + AssetName + " Spreadsheet content");

	        IList<IList<object>> values = FetchSheetValues();

	        SpreadsheetsResource.GetRequest request2 = GoogleSheetConnector.GetInstance().Service.Spreadsheets.Get(SheetId);
	        request2.Ranges = SheetRange;
	        request2.IncludeGridData = true;
	        Spreadsheet sheet = request2.Execute();
	        IList<GridData> grid = sheet.Sheets[0].Data;

	        //Clearing Asset File
	        string outDirectory = Path.GetDirectoryName(outFilePath);
	        if (!Directory.Exists(outDirectory))
	        {
		        Directory.CreateDirectory(outDirectory);
	        }

	        //Getting all Sheet entries and dumping them into output text asset in right format
	        Console.WriteLine("Extracting to " + FilePathWithoutExtension  + ".csv");
	        using (StreamWriter sw = File.CreateText(outFilePath))
	        {
                //Write header

                sw.Write("Translated");
                sw.Write('\t');
                sw.Write("Original");
            
                sw.Write('\n');

                if (values != null && values.Count > 0)
    	        {
    		        for (int gridI = 0; gridI < grid.Count; gridI++)
    		        {
                        var gridData = grid[gridI];
    			        //For each row
    			        for (int rowI = 0; rowI < values.Count; rowI++)
    			        {
                            var row = gridData.RowData[rowI];
				        

    				        SheetCellWithColor[] rowRaw = new SheetCellWithColor[row.Values.Count];
    				        for (int i = 0; i < row.Values.Count; i++)
    				        {
    					        rowRaw[i] = new SheetCellWithColor(row.Values[i]);
    				        }


                            var rowValues = values[rowI];
                            AssetEntry thisEntry = new AssetEntry(VariableDefinitions);
                            thisEntry.PopulateBySheetRow(rowValues);
                            thisEntry.AppendToCSV(sw, rowRaw, acceptableColors);
    			        }
    		        }
    	        }

	        }
        }

        //Sends the queued requests as one Sheets batch update and empties the list
        public void SendUpdateRequests(List<Request> updateRequests)
        {
            if (updateRequests.Count > 0)
            {
                Console.WriteLine("Sending " + updateRequests.Count + " Requests to Google API...");
                BatchUpdateSpreadsheetRequest batchUpdate = new BatchUpdateSpreadsheetRequest();
                batchUpdate.Requests = updateRequests;
                var updateRequest = GoogleSheetConnector.GetInstance().Service.Spreadsheets.BatchUpdate(batchUpdate, SheetId);
                updateRequest.Execute();

                updateRequests.Clear();
            }
        }

        //The rows of SheetRange, or an empty list when the sheet has none (the API returns null then)
        protected IList<IList<object>> FetchSheetValues()
        {
            SpreadsheetsResource.ValuesResource.GetRequest request = GoogleSheetConnector.GetInstance().Service.Spreadsheets.Values.Get(SheetId, SheetRange);
            return request.Execute().Values ?? new List<IList<object>>();
        }

        //Reads the sheet into entries keyed by keyOf(row) and records their translations as known translations.
        //Entry.Row is the 1 based index below the header row.
        protected Dictionary<string, TEntry> LoadSheetEntries<TEntry>(Func<TEntry> createEntry, Func<IList<object>, string> keyOf) where TEntry : AssetEntry
        {
            Console.WriteLine("Getting " + AssetName + " Spreadsheet content");

            Dictionary<string, TEntry> entries = new Dictionary<string, TEntry>();
            int sheetRow = 1;
            foreach (IList<object> row in FetchSheetValues())
            {
                TEntry entry = createEntry();
                entry.PopulateBySheetRow(row);
                entry.Row = sheetRow++;

                string key = keyOf(row);
                if (entries.ContainsKey(key))
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("Detected multiple entries with key " + key + " in row " + (entry.Row + 1) + "! Using last one...");
                    Console.ForegroundColor = ConsoleColor.White;
                }
                entries[key] = entry;
                entry.PopulateKnownTranslations();
            }

            return entries;
        }

        //Feeds every game row into its sheet entry (creating new entries for new keys) and sends the resulting sheet
        //updates in batches of batchSize. Machine translates new texts on the way.
        protected void SendEntryUpdates<TEntry>(Dictionary<string, TEntry> entries, IEnumerable<(string Key, Action<TEntry> Populate)> gameRows, Func<TEntry> createEntry, int batchSize) where TEntry : AssetEntry
        {
            ITranslationSource translations = MachineTranslator.TranslationManager.GetInstance();
            List<Request> updateRequests = new List<Request>();
            foreach (var gameRow in gameRows)
            {
                if (!entries.TryGetValue(gameRow.Key, out TEntry entry))
                {
                    entry = createEntry();
                    entries[gameRow.Key] = entry;
                }

                gameRow.Populate(entry);
                updateRequests.AddRange(entry.TranslateAndBuildUpdateRequests(translations));

                if (updateRequests.Count >= batchSize)
                {
                    SendUpdateRequests(updateRequests);
                }
            }

            SendUpdateRequests(updateRequests);
        }

        protected static void ReportUnreferencedEntries<TEntry>(Dictionary<string, TEntry> entries) where TEntry : AssetEntry
        {
            foreach (var pair in entries)
            {
                if (!pair.Value.FoundInGameData)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("Unreferenced Entry " + pair.Key + " in Row " + (pair.Value.Row + 1));
                    Console.ForegroundColor = ConsoleColor.White;
                }
            }
        }

        public virtual void UpdateSheetFromGameFile(string inputFolder)
        {
            string gameFilePath = inputFolder + Path.DirectorySeparatorChar + FilePathWithoutExtension + ".bytes";
            Dictionary<string, AssetEntry> entries = LoadSheetEntries(() => new AssetEntry(VariableDefinitions), row => AssetVariable.CellAt(row, 0));

            Console.WriteLine("Comparing with games version and calculating updates...");
            string[] lines = File.ReadAllLines(gameFilePath);
            if (lines.Length > 0)
            {
                int columns = lines[0].Split('\t').Length;
                if (columns != VariableDefinitions.Count)
                {
                    //Comparing anyway would write values into the wrong columns of the sheet
                    throw new InvalidDataException(AssetName + " changed format: the game file has " + columns + " columns, the sheet definition " + VariableDefinitions.Count);
                }
            }

            SendEntryUpdates(entries, GameFileRows(lines), () => new AssetEntry(VariableDefinitions), 200);
            ReportUnreferencedEntries(entries);

            Console.WriteLine("Done!");
            Console.WriteLine("");
        }

        //One row per tab separated line of the game asset file, keyed by its first column
        private IEnumerable<(string Key, Action<AssetEntry> Populate)> GameFileRows(string[] lines)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                Console.Title = "[" + AssetName + "] Processing " + i + "/" + lines.Length;
                string[] data = lines[i].Split('\t');
                yield return (data[0], entry => entry.PopulateByGameAssetRow(data));
            }
        }

        //The sheet rows as text patches (original -> translation), longest original first so a patch never
        //replaces part of a longer text that has its own patch
        protected List<AssetEntry> LoadPatches()
        {
            Console.WriteLine("Getting " + AssetName + " Spreadsheet content");

            List<AssetEntry> patches = new List<AssetEntry>();
            foreach (IList<object> row in FetchSheetValues())
            {
                AssetEntry patch = new AssetEntry(VariableDefinitions);
                patch.PopulateBySheetRow(row);

                //An empty original cannot be searched for, an empty translation would delete the text
                if (!string.IsNullOrEmpty(patch.Variables[0].OriginalValue) && !string.IsNullOrEmpty(patch.Variables[0].Translation))
                {
                    patches.Add(patch);
                }
            }

            patches.Sort((a, b) => b.Variables[0].OriginalValue.Length.CompareTo(a.Variables[0].OriginalValue.Length));
            return patches;
        }

        protected static string ApplyPatches(string text, List<AssetEntry> patches)
        {
            foreach (AssetEntry patch in patches)
            {
                text = text.Replace(patch.Variables[0].OriginalValue, patch.Variables[0].Translation);
            }
            return text;
        }

        //Patches every *.bytes file of inputFolder into outputFolder as .json. A file whose patched JSON is invalid
        //is not written (the game then keeps the original); the paths of those are returned.
        protected List<string> PatchJsonFiles(string inputFolder, string outputFolder, List<AssetEntry> patches)
        {
            Directory.CreateDirectory(outputFolder);
            Console.WriteLine("Patching " + AssetName + " files from " + inputFolder + " into " + outputFolder);

            List<string> invalidFiles = new List<string>();
            string[] files = Directory.GetFiles(inputFolder, "*.bytes");
            for (int i = 0; i < files.Length; i++)
            {
                Console.Title = "[" + AssetName + "] Processing " + i + "/" + files.Length + " => " + files[i];
                string data = ApplyPatches(File.ReadAllText(files[i]), patches);
                string outFilePath = Path.Combine(outputFolder, Path.GetFileNameWithoutExtension(files[i]) + ".json");

                if (!IsValidJson(data))
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("Invalid export JSON, not written: " + outFilePath);
                    Console.ForegroundColor = ConsoleColor.White;
                    invalidFiles.Add(outFilePath);
                    continue;
                }

                File.WriteAllText(outFilePath, data);
            }

            return invalidFiles;
        }

        protected void ThrowIfAnyInvalid(List<string> invalidFiles)
        {
            if (invalidFiles.Count > 0)
            {
                throw new InvalidDataException(invalidFiles.Count + " " + AssetName + " file(s) were not exported because the patched JSON is invalid: " + string.Join(", ", invalidFiles));
            }
        }

        //Sheet row (1 based, as displayed in the UI) of the last row that has content in column A
        protected int GetLastContentRow()
        {
            SpreadsheetsResource.ValuesResource.GetRequest request = GoogleSheetConnector.GetInstance().Service.Spreadsheets.Values.Get(SheetId, "A2:A");
            ValueRange response = request.Execute();
            int rowsWithContent = response.Values == null ? 0 : response.Values.Count;
            return rowsWithContent + 1;
        }

        //Counts one grid response into the stats. Rows the API returns without any cell data are skipped.
        protected void AccumulateTranslationStats(IList<GridData> grid, List<TranslationStatEntry> stats)
        {
            AssetEntry tmpEntry = new AssetEntry(VariableDefinitions);
            foreach (GridData gridData in grid)
            {
                if (gridData.RowData == null)
                {
                    continue;
                }

                //For each row
                foreach (var row in gridData.RowData)
                {
                    if (row.Values == null)
                    {
                        continue;
                    }

                    SheetCellWithColor[] rowRaw = new SheetCellWithColor[row.Values.Count];
                    for (int i = 0; i < row.Values.Count; i++)
                    {
                        rowRaw[i] = new SheetCellWithColor(row.Values[i]);
                    }

                    tmpEntry.CalculateTranslationStats(rowRaw, stats);
                }
            }
        }

        public virtual void GetTranslationStats(List<TranslationStatEntry> stats)
        {
            Console.WriteLine("Calculating Translation Statistic for " + AssetName);
            SpreadsheetsResource.GetRequest request = GoogleSheetConnector.GetInstance().Service.Spreadsheets.Get(SheetId);
            request.Ranges = SheetRange;
            request.IncludeGridData = true;
            Spreadsheet sheet = request.Execute();
            AccumulateTranslationStats(sheet.Sheets[0].Data, stats);
        }
    }
}