using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Google.Apis.Sheets.v4.Data;
using PoW_Tool_SheetUtilities.Handler;
using PoW_Tool_SheetUtilities.Handler.BattleAssets;
using PoW_Tool_SheetUtilities.Handler.TextAssets;

namespace PoW_Tool_SheetUtilities
{
    internal class SpreadsheetUpdater
    {
        private static readonly List<AssetHandler> _Handlers = new List<AssetHandler>()
        {
            new SkillAssetHandler(),
            new BattleAssetHandler(),
            new MantraAssetHandler(),
            new BufferAssetHandler(),
            new AdjustmentAssetHandler(),
            new CinameticAssetHandler(),
            new NoteDescriptionAssetHandler(),
            new GameFormulaAssetHandler(),
            new HelpAssetHandler(),
            new HelpDescriptionAssetHandler(),
            new TalentAssetHandler(),
            new ShopAssetHandler(),
            new RewardAssetHandler(),
            new RefiningAssetHandler(),
            new MapAssetHandler(),
            new ForgeAssetHandler(),
            new FavorabilityAssetHandler(),
            new EvaluationAssetHandler(),
            new ElectiveAssetHandler(),
            new CharacterExteriorAssetHandler(),
            new CharacterBehaviourAssetHandler(),
            new BookAssetHandler(),
            new TraitAssetHandler(),
            new StringTableAssetHandler(),
            new QuestAssetHandler(),
            new PropsAssetHandler(),
            new NurturanceAssetHandler(),
            new EventCubeAssetHandler(),
            new NpcAssetHandler(),
            new CharacterInfoAssetHandler(),
            new BattleAreaAssetHandler(),
            new AchievementAssetHandler(),
            new AlchemyAssetHandler(),
            new RoundAssetHandler(),
            new RegistrationBonusAssetHandler(),
            new NurturanceIdleAssetHandler(),
            new TalkAssetHandler(),
            new EndingIdsAssetHandler(),
            new EndingTranslationsAssetHandler(),
        };

        //Selects the handlers to run. sheetFilter is a comma separated list of asset names, null or empty means all of them.
        private static List<AssetHandler> SelectHandlers(string sheetFilter)
        {
            if (string.IsNullOrWhiteSpace(sheetFilter))
            {
                return _Handlers;
            }

            string[] wanted = sheetFilter.Split(',');
            List<AssetHandler> selected = new List<AssetHandler>();
            foreach (string name in wanted)
            {
                string trimmedName = name.Trim();
                if (trimmedName.Length == 0)
                {
                    continue;
                }

                AssetHandler handler = _Handlers.Find(h => string.Equals(h.AssetName, trimmedName, StringComparison.OrdinalIgnoreCase));
                if (handler == null)
                {
                    throw new ArgumentException("Unknown sheet '" + trimmedName + "'. Known sheets: " + string.Join(", ", KnownSheetNames()));
                }

                selected.Add(handler);
            }

            return selected;
        }

        internal static List<string> KnownSheetNames()
        {
            List<string> names = new List<string>();
            foreach (AssetHandler handler in _Handlers)
            {
                names.Add(handler.AssetName);
            }
            names.Sort();
            return names;
        }

        //The sheets are only throttled against each other, a single sheet does not need to wait
        private static void Throttle(int handlerCount, int milliseconds)
        {
            if (handlerCount > 1)
            {
                Thread.Sleep(milliseconds);
            }
        }

        //Google API and network failures are worth retrying, a wrong sheet id, a changed asset format or an
        //unwritable path is not: those fail at once instead of looping
        private static bool IsTransient(Exception e)
        {
            return e is Google.GoogleApiException
                || e is System.Net.Http.HttpRequestException
                || e is System.Net.WebException
                || e is System.Threading.Tasks.TaskCanceledException;
        }

        //Runs operation on every handler, retrying transient failures, with the same throttling between sheets
        private static void ForEachHandler(List<AssetHandler> handlers, Action<AssetHandler> operation, int throttleMilliseconds)
        {
            const int attempts = 3;
            const int retryDelayMilliseconds = 30000;

            foreach (AssetHandler handler in handlers)
            {
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        operation(handler);
                        break;
                    }
                    catch (Exception e) when (attempt < attempts && IsTransient(e))
                    {
                        Console.WriteLine("Attempt " + attempt + " for " + handler.AssetName + " failed, retrying: " + e.Message);
                        Thread.Sleep(retryDelayMilliseconds);
                    }
                }

                Throttle(handlers.Count, throttleMilliseconds);
            }
        }

        public static void UpdateSpreadsheetsFromGameFiles(string sheetFilter = null)
        {
            string inputFolder = Environment.CurrentDirectory + Path.DirectorySeparatorChar + "Input";
            ForEachHandler(SelectHandlers(sheetFilter), handler => handler.UpdateSheetFromGameFile(inputFolder), 5000);
        }

        public static void ExportToMod(string outputFolder, string sheetFilter = null)
        {
            ForEachHandler(SelectHandlers(sheetFilter), handler => handler.BuildGameDataFromSheet(outputFolder), 5000);
        }

        internal static void GetTranslationStats(List<TranslationStatEntry> stats, string sheetFilter = null)
        {
            ForEachHandler(SelectHandlers(sheetFilter), handler => handler.GetTranslationStats(stats), 10000);
        }

        internal static void ExportTranslatedLinesToCSV(string outPath, List<Color> acceptableColors, string sheetFilter = null)
        {
            List<AssetHandler> supported = new List<AssetHandler>();
            foreach (AssetHandler handler in SelectHandlers(sheetFilter))
            {
                if (handler.SupportsCsvExport)
                    supported.Add(handler);
                else
                    Console.WriteLine("Skipping " + handler.AssetName + ": CSV export is not supported for this asset");
            }

            ForEachHandler(supported, handler => handler.ExportTranslatedLinesToCSV(outPath, acceptableColors), 60000);
        }
    }
}
