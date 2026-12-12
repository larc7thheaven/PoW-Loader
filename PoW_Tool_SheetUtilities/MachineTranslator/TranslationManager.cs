using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PoW_Tool_SheetUtilities.MachineTranslator
{
    internal class TranslationManager : ITranslationSource
    {
        private readonly List<ITranslator> Translators;

        private static TranslationManager __Instance;

        public static TranslationManager GetInstance()
        {
            if (__Instance == null)
            {
                __Instance = new TranslationManager();
            }

            return __Instance;
        }

        private TranslationManager()
        {
            Translators = new List<ITranslator>
            {
                new DeepL()
            };
        }

        public string MachineTranslate(string text, string standardizedTerm)
        {
            return Translate(text, new string[0], new string[0], standardizedTerm);
        }

        //null when there is no known translation
        public string GetKnownTranslation(string original)
        {
            return KnownTranslationHandler.GetInstance().TryGetKnownTranslation(original, out string translation) ? translation : null;
        }

        public string Translate(string original, string[] beforeContext, string[] afterContext, string standardizedTerm)
        {
            if (string.IsNullOrEmpty(original) || original == "0")
            {
                return original;
            }

            //We check if a known translation is available
            if (KnownTranslationHandler.GetInstance().TryGetKnownTranslation(original, out string knownTranslation))
                return knownTranslation;

            //We MTL it
            foreach (var translator in Translators)
            {
                if (translator.IsUseable())
                {
                    TranslationRequest req = new TranslationRequest(original, beforeContext, afterContext, standardizedTerm);
                    string translated = translator.Translate(req);

                    if (translated != null)
                    {
                        req.TranslatedText = NormalizeTranslation(translated);

                        //We got a valid translation, returning it...
                        KnownTranslationHandler.GetInstance().AddTranslation(original, req.TranslatedText);
                        return req.TranslatedText;
                    }
                }
            }

            Console.WriteLine("[ERROR] No translator successfully translated the input " + original);
            return original;
        }

        //"{name_1}{friend_2}" -> "{friend_2} {name_1}": English puts the title before the name
        private static readonly Regex NameTitleOrder =
            new Regex(@"\{(name_\d)\}\{((?:friend|address)_\d|junior|senior)\}");

        internal static string NormalizeTranslation(string text)
        {
            //HTML entities returned by the translators
            text = text.Replace(@"&#39;", @"'");
            text = text.Replace(@"&quot;", @"""");

            //Translators capitalize placeholders at sentence start
            text = text.Replace(@"{Name", @"{name");
            text = text.Replace(@"{Friend", @"{friend");
            text = text.Replace(@"{Junior", @"{junior");
            text = text.Replace(@"{Senior", @"{senior");

            text = NameTitleOrder.Replace(text, "{$2} {$1}");

            //Escape sequences
            text = text.Replace("\\ \" ", "\\\"");
            text = text.Replace("\\ \"", "\\\"");
            return text;
        }
    }
}
