using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using DeepL;

namespace PoW_Tool_SheetUtilities.MachineTranslator
{
    internal class DeepL : ITranslator
    {
        private Translator _Translator = null;
        private static string _kAuthFilePath = "DeepL_ApiKey.txt";
        private DateTime _LastTranslatedTime = new DateTime(0);
        private static int _kMSBetweenTranslations = 100;

        private bool _Useable = false;

        public DeepL()
        {
            if (!File.Exists(_kAuthFilePath))
            {
                return;
            }

            var apiKey = File.ReadAllLines(_kAuthFilePath)[0];
            _Translator = new Translator(apiKey);
            _Useable = true;
        }

        private static readonly Regex cjkCharRegex = new Regex(@"\p{IsCJKUnifiedIdeographs}");

        public static bool IsChinese(char c)
        {
            return cjkCharRegex.IsMatch(c.ToString());
        }

        public string Translate(TranslationRequest req)
        {
            if (req.Text.Length == 0)
            {
                req.TranslatedText = "";
                return req.TranslatedText;
            }

            //If the text contains no chinese characters, we just return the text itself
            if (!req.Standardized.Any(z => IsChinese(z)))
            {
                req.TranslatedText = req.Standardized;
                return req.TranslatedText;
            }

            //Rate limiting: keep at least _kMSBetweenTranslations between two API calls
            var msPassed = (DateTime.Now - _LastTranslatedTime).TotalMilliseconds;
            if (msPassed < _kMSBetweenTranslations)
            {
                Thread.Sleep(_kMSBetweenTranslations - (int)msPassed);
            }

            req.TranslatedText = _Translator.TranslateTextAsync(
                    req.Standardized,
                    LanguageCode.Chinese,
                    LanguageCode.EnglishAmerican,
                    new TextTranslateOptions { PreserveFormatting = true }
                ).GetAwaiter().GetResult().Text;
            _LastTranslatedTime = DateTime.Now;
            return req.TranslatedText;
        }

        public bool IsUseable()
        {
            return _Useable;
        }
    }
}