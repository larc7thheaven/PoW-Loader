using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;

using System;
using System.Collections.Generic;
using System.IO;

namespace PoW_Tool_SheetUtilities.Handler.BattleAssets
{
    public class BufferAsset : AssetEntry
    {
        public void PopulateByGameAssetRow(string fileName, string[] row)
        {
            //Setting fileName
            Variables[0].SetNewOriginal(fileName);
            //Setting other variables
            int columnIndex = 0;
            for (int i = 1; i < VariableDefinitions.Count; i++) //Skipping filePath
                Variables[i].SetNewOriginal(row[columnIndex++]);
        }

        public BufferAsset(List<AssetVariableDefinition> variableDefinitions)
        {
            VariableDefinitions = variableDefinitions;
            Variables = new AssetVariable[VariableDefinitions.Count];
            for (int i = 0; i < VariableDefinitions.Count; i++)
            {
                AssetVariableDefinition varDef = VariableDefinitions[i];
                Variables[i] = new AssetVariable(varDef);
            }
        }

        public new void AppendToFile(StreamWriter sw)
        {
            for (int i = 1; i < VariableDefinitions.Count; i++)
            {
                if (i > 1)
                {
                    sw.Write('\t');
                }
                Variables[i].AppendToFile(sw);
            }

            sw.Write('\r');
            sw.Write('\n');
        }
    }

    public class BufferAssetHandler : AssetHandler
    {
        public BufferAsset[] Variables;

        public BufferAssetHandler()
        {
            SheetId = "149AKUIe9dudiedmI99tGd0WxC-YmE30TgaZYEo2vNyg";
            AssetName = "Buffer";
            SheetRange = "A2:P";
            FilePathWithoutExtension = "chs" + Path.DirectorySeparatorChar + "battle" + Path.DirectorySeparatorChar + "merge" + Path.DirectorySeparatorChar + "Buffer";
            OutputExtension = ".txt";

            VariableDefinitions = new List<AssetVariableDefinition>()
            {
                new AssetVariableDefinition()
                {
                    Name = "FileName",
                    VariableType = AssetVariableType.NoTranslate
                },
                new AssetVariableDefinition()
                {
                    Name = "ID",
                    VariableType = AssetVariableType.NoTranslate
                },
                new AssetVariableDefinition()
                {
                    Name = "BuffName",
                    VariableType = AssetVariableType.Translate
                },
                new AssetVariableDefinition()
                {
                    Name = "Description",
                    VariableType = AssetVariableType.Translate
                },
                new AssetVariableDefinition()
                {
                    Name = "Tooltip",
                    VariableType = AssetVariableType.Translate
                },
                new AssetVariableDefinition()
                {
                    Name = "Buff Category",
                    VariableType = AssetVariableType.NoTranslate
                },
                new AssetVariableDefinition()
                {
                    Name = "PosNeg",
                    VariableType = AssetVariableType.NoTranslate
                },
                new AssetVariableDefinition()
                {
                    Name = "N",
                    VariableType = AssetVariableType.NoTranslate
                },
                new AssetVariableDefinition()
                {
                    Name = "O",
                    VariableType = AssetVariableType.NoTranslate
                },
                new AssetVariableDefinition()
                {
                    Name = "Script",
                    VariableType = AssetVariableType.NoTranslate
                },
            };
        }

        public override void BuildGameDataFromSheet(string outRootPath)
        {
            string mergeFilePath = outRootPath + Path.DirectorySeparatorChar + FilePathWithoutExtension + OutputExtension;
            Console.WriteLine("Getting " + AssetName + " Spreadsheet content");

            IList<IList<object>> values = FetchSheetValues();

            //Clearing Asset File
            string outDirectory = Path.GetDirectoryName(mergeFilePath);
            if (!Directory.Exists(outDirectory))
            {
                Directory.CreateDirectory(outDirectory);
            }

            string scheduleRelativeFolderPath = Path.DirectorySeparatorChar + "chs" + Path.DirectorySeparatorChar + "battle" + Path.DirectorySeparatorChar + "buffer";
            string bufferFolderPath = outRootPath + Path.DirectorySeparatorChar + scheduleRelativeFolderPath;

            //Getting all Sheet entries and dumping them into Talk.txt in right format
            Console.WriteLine("Extracting to " + FilePathWithoutExtension + OutputExtension + " and the buffer folder");
            using (StreamWriter mergeFileWriter = File.CreateText(mergeFilePath))
            {
                if (values != null && values.Count > 0)
                {
                    foreach (var row in values)
                    {
                        BufferAsset thisEntry = new BufferAsset(VariableDefinitions);
                        thisEntry.PopulateBySheetRow(row);

                        //Writing to merge file
                        thisEntry.AppendToFile(mergeFileWriter);

                        //Writting to .json file
                        string fileName = thisEntry.Variables[0].OriginalValue;
                        string filePath = bufferFolderPath + Path.DirectorySeparatorChar + fileName;
                        outDirectory = Path.GetDirectoryName(filePath);
                        if (!Directory.Exists(outDirectory))
                        {
                            Directory.CreateDirectory(outDirectory);
                        }

                        using (StreamWriter scheduleFileWriter = File.CreateText(filePath))
                        {
                            thisEntry.AppendToFile(scheduleFileWriter);
                        }
                    }
                }

            }
        }

        public override void UpdateSheetFromGameFile(string inputFolder)
        {
            string bufferFolderPath = inputFolder + Path.DirectorySeparatorChar + "chs" + Path.DirectorySeparatorChar + "battle" + Path.DirectorySeparatorChar + "buffer";

            //Keyed by the .json file name in column A
            Dictionary<string, BufferAsset> entries = LoadSheetEntries(() => new BufferAsset(VariableDefinitions), row => AssetVariable.CellAt(row, 0));

            Console.WriteLine("Comparing with games version and calculating updates...");
            SendEntryUpdates(entries, BufferFileRows(bufferFolderPath), () => new BufferAsset(VariableDefinitions), 100);
        }

        //One row per buffer file: a single tab separated line, keyed by its .json file name
        private IEnumerable<(string Key, Action<BufferAsset> Populate)> BufferFileRows(string bufferFolderPath)
        {
            string[] files = Directory.GetFiles(bufferFolderPath, "*.bytes");
            for (int i = 0; i < files.Length; i++)
            {
                string bufferFileName = Path.GetFileNameWithoutExtension(files[i]) + ".json";
                Console.Title = "[" + AssetName + "] Processing " + i + "/" + files.Length + " => " + bufferFileName;

                string[] data = File.ReadAllText(files[i]).Split('\t');
                data[data.Length - 1] = data[data.Length - 1].Replace("\r", "").Replace("\n", "");

                yield return (bufferFileName, entry => entry.PopulateByGameAssetRow(bufferFileName, data));
            }
        }

        //Rows of this asset are patches, not one line per sheet row, so there is no CSV layout for them
        public override bool SupportsCsvExport => false;
    }
}