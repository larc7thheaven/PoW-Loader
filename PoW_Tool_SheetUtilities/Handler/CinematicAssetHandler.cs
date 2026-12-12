using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PoW_Tool_SheetUtilities.Handler
{
    internal class CinematicAssetHandler : AssetHandler
    {
        public CinematicAssetHandler()
        {
            SheetId = "1MENoj_ycnHNAjFAo64RJru4YY80Bhxo9Z2lqgUPCwkc";
            AssetName = "Cinametics"; // Spelled like the tab in the translation spreadsheet
            SheetRange = "A2:C";
            FilePathWithoutExtension = "";
            OutputExtension = ".json";

            VariableDefinitions = new List<AssetVariableDefinition>()
            {
                new AssetVariableDefinition()
                {
                    Name = "Translate",
                    VariableType = AssetVariableType.Translate
                },
            };
        }

        //The whole ChangCharactereName(...) call is translated as one text, it contains surname and name
        private static readonly Regex ChangeCharacterNameRegex = new Regex(@"(""{ \\""ChangCharactereName\\"" : \\"".*\\"", \\""(.*)\\"", \\""(.*)\\""})");

        public static List<string> GetPatchableTexts(string data)
        {
            List<string> texts = new List<string>();
            for (Match m = ChangeCharacterNameRegex.Match(data); m.Success; m = m.NextMatch())
            {
                texts.Add(m.Groups[1].Value);
            }
            return texts;
        }

        public override void UpdateSheetFromGameFile(string inputFolder)
        {
            string cinematicFolder = inputFolder + Path.DirectorySeparatorChar + "chs" + Path.DirectorySeparatorChar + "cinematic";

            //Columns: A translation, B original, C standardized term
            Dictionary<string, AssetEntry> entries = LoadSheetEntries(() => new AssetEntry(VariableDefinitions), row => AssetVariable.CellAt(row, 1));

            Console.WriteLine("Searching for important entries in cinametic files...");
            List<string> toTranslate = new List<string>();
            string[] files = Directory.GetFiles(cinematicFolder, "*.bytes");
            for (int i = 0; i < files.Length; i++)
            {
                Console.Title = "[" + AssetName + "] Processing " + i + "/" + files.Length;
                toTranslate.AddRange(GetPatchableTexts(File.ReadAllText(files[i])));
            }

            SendEntryUpdates(entries, toTranslate.Distinct().Select(text => (text, (Action<AssetEntry>)(entry => entry.PopulateByGameAssetRow(new string[] { text })))), () => new AssetEntry(VariableDefinitions), 250);
            ReportUnreferencedEntries(entries);

            Console.WriteLine("Done!");
            Console.WriteLine("");
        }

        public override void BuildGameDataFromSheet(string outRootPath)
        {
            List<AssetEntry> patches = LoadPatches();

            string cinematicRelativeFolder = "chs" + Path.DirectorySeparatorChar + "cinematic";
            string inputFolder = Environment.CurrentDirectory + Path.DirectorySeparatorChar + "Input" + Path.DirectorySeparatorChar + cinematicRelativeFolder;
            ThrowIfAnyInvalid(PatchJsonFiles(inputFolder, outRootPath + Path.DirectorySeparatorChar + cinematicRelativeFolder, patches));

            Console.WriteLine("Done!");
            Console.WriteLine("");
        }

        //Rows of this asset are patches, not one line per sheet row, so there is no CSV layout for them
        public override bool SupportsCsvExport => false;
    }
}