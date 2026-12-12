using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;

using Newtonsoft.Json.Linq;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PoW_Tool_SheetUtilities.Handler.BattleAssets
{
    public class BattleAssetHandler : AssetHandler
    {
        private static string BattleResultChangeWinTipRegexPattern = @"{ \\""BattleResultChangeWinTip\\"" : \\""(.*)\\""}";
        private static Regex _BattleResultChangeWinTipRegex = new Regex(BattleResultChangeWinTipRegexPattern);

        private static string BattleResultChangeLoseTipRegexPattern = @"{ \\""BattleResultChangeLoseTip\\"" : \\""(.*)\\""}";
        private static Regex BattleResultChangeLoseTipRegex = new Regex(BattleResultChangeLoseTipRegexPattern);

        private static string BattleResultAddSecondaryGoalRegexPattern = @"{ \\""BattleResultAddSecondaryGoal\\"" : \\""(.*)\\"", \\""(.*)\\""}";
        private static Regex BattleResultAddSecondaryGoalRegex = new Regex(BattleResultAddSecondaryGoalRegexPattern);

        public BattleAssetHandler()
        {
            SheetId = "1Rva4xUTKRovzb8rXKEwC7gzSFjCJVuUwVaP1rymGNi0";
            AssetName = "Battle";
            SheetRange = "A2:D";
            FilePathWithoutExtension = "chs" + Path.DirectorySeparatorChar + "battle" + Path.DirectorySeparatorChar + "merge" + Path.DirectorySeparatorChar + "Schedule";
            OutputExtension = ".txt";

            VariableDefinitions = new List<AssetVariableDefinition>()
            {
                new AssetVariableDefinition()
                {
                    Name = "Translate",
                    VariableType = AssetVariableType.Translate
                },
                new AssetVariableDefinition()
                {
                    Name = "Type",
                    VariableType = AssetVariableType.NoTranslate
                }
            };
        }

        public class ToPatchInstance
        {
            public string ToPatch;
            public string Type;

            public ToPatchInstance(string v, string t)
            {
                ToPatch = v;
                Type = t;
            }
        }

        //Sheet key of a patch: the same text can appear with different types
        private static string PatchKey(string text, string type)
        {
            return type + "\u0001" + text;
        }

        public List<ToPatchInstance> GetPatchableInstances(string data)
        {
            List<ToPatchInstance> patchables = new List<ToPatchInstance>();

            Match m = _BattleResultChangeWinTipRegex.Match(data);
            while (m.Success)
            {
                //Console.WriteLine("----------");
                patchables.Add(new ToPatchInstance(m.Groups[1].Value, "WinTipChange"));

                m = m.NextMatch();
            }

            m = BattleResultChangeLoseTipRegex.Match(data);
            while (m.Success)
            {
                //Console.WriteLine("----------");
                patchables.Add(new ToPatchInstance(m.Groups[1].Value, "LoseTipChange"));

                m = m.NextMatch();
            }

            m = BattleResultAddSecondaryGoalRegex.Match(data);
            while (m.Success)
            {
                //Console.WriteLine("----------");
                patchables.Add(new ToPatchInstance(m.Groups[2].Value, "AddSecondaryGoal"));

                m = m.NextMatch();
            }

            return patchables;
        }

        public override void UpdateSheetFromGameFile(string inputFolder)
        {
            string scheduleFolderPath = inputFolder + Path.DirectorySeparatorChar + "chs" + Path.DirectorySeparatorChar + "battle" + Path.DirectorySeparatorChar + "schedule";

            //Columns: A translation, B original, C standardized term, D type
            Dictionary<string, AssetEntry> entries = LoadSheetEntries(() => new AssetEntry(VariableDefinitions), row => PatchKey(AssetVariable.CellAt(row, 1), AssetVariable.CellAt(row, 3)));

            Console.WriteLine("Searching for important entries in battle schedule files...");
            List<ToPatchInstance> toPatch = new List<ToPatchInstance>();
            string[] files = Directory.GetFiles(scheduleFolderPath, "*.bytes");
            for (int i = 0; i < files.Length; i++)
            {
                string scheduleFileName = Path.GetFileNameWithoutExtension(files[i]) + ".json";
                Console.Title = "[" + AssetName + "] Processing " + i + "/" + files.Length + " => " + scheduleFileName;

                string content = File.ReadAllText(files[i]);
                try
                {
                    JObject obj = JObject.Parse(content);
                    toPatch.Add(new ToPatchInstance((string)obj["WinTip"], "WinTip"));
                    toPatch.Add(new ToPatchInstance((string)obj["LoseTip"], "LoseTip"));
                    toPatch.AddRange(GetPatchableInstances(content));
                }
                catch (Newtonsoft.Json.JsonException)
                {
                    //Might be outdated file/wrong format
                    Console.WriteLine("Outdated or otherwise broken battle schedule file " + scheduleFileName);
                }
            }

            Console.WriteLine("Patching...");
            SendEntryUpdates(entries, PatchRows(toPatch), () => new AssetEntry(VariableDefinitions), 10);
        }

        private IEnumerable<(string Key, Action<AssetEntry> Populate)> PatchRows(List<ToPatchInstance> toPatch)
        {
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < toPatch.Count; i++)
            {
                ToPatchInstance patch = toPatch[i];
                if (string.IsNullOrEmpty(patch.ToPatch))
                {
                    continue;
                }

                string key = PatchKey(patch.ToPatch, patch.Type);
                if (!seen.Add(key))
                {
                    continue;
                }

                Console.Title = "[" + AssetName + "] Patching " + i + "/" + toPatch.Count + " => " + patch.ToPatch;
                yield return (key, entry => entry.PopulateByGameAssetRow(new string[] { patch.ToPatch, patch.Type }));
            }
        }

        public override void BuildGameDataFromSheet(string outRootPath)
        {
            List<AssetEntry> patches = LoadPatches();

            string inputRoot = Environment.CurrentDirectory + Path.DirectorySeparatorChar + "Input" + Path.DirectorySeparatorChar;
            string scheduleRelativeFolderPath = "chs" + Path.DirectorySeparatorChar + "battle" + Path.DirectorySeparatorChar + "schedule";
            string mergeFileInputPath = inputRoot + FilePathWithoutExtension + ".bytes";
            string mergeFileOutPath = outRootPath + Path.DirectorySeparatorChar + FilePathWithoutExtension + OutputExtension;
            Directory.CreateDirectory(Path.GetDirectoryName(mergeFileOutPath));

            List<string> invalidFiles = PatchJsonFiles(inputRoot + scheduleRelativeFolderPath, outRootPath + Path.DirectorySeparatorChar + scheduleRelativeFolderPath, patches);

            Console.WriteLine("Patching merged battle schedule file!");
            Console.Title = "[" + AssetName + "] Processing merged file...";
            File.WriteAllText(mergeFileOutPath, ApplyPatches(File.ReadAllText(mergeFileInputPath), patches));

            ThrowIfAnyInvalid(invalidFiles);

            Console.WriteLine("Done!");
            Console.WriteLine("");
        }

        //Rows of this asset are patches, not one line per sheet row, so there is no CSV layout for them
        public override bool SupportsCsvExport => false;
    }
}