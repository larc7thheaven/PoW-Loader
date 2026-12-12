using System.IO;

namespace PoW_Tool_SheetUtilities.MachineTranslator
{
    using Yandex.Translator;

    internal class YandexTranslator : ITranslator
    {
        private string _APIKey;
        private bool _Useable = false;
        private IYandexTranslator _Translator;

        public YandexTranslator()
        {
            if (!File.Exists("YandexApiKey.txt"))
            {
                return;
            }

            _APIKey = File.ReadAllLines("YandexApiKey.txt")[0];
            _Useable = true;
            _Translator = Yandex.Translator(api => api.ApiKey(_APIKey).Format(ApiDataFormat.Json));
        }

        public string Translate(TranslationRequest req)
        {
            req.TranslatedText = _Translator.Translate("zh-en", req.Text).Text;
            return req.TranslatedText;
        }

        public bool IsUseable()
        {
            return _Useable;
        }
    }
}