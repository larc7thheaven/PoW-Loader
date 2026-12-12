namespace PoW_Tool_SheetUtilities.MachineTranslator
{
    internal class TranslationRequest
    {
        public string[] PreContext;
        public string[] PostContext;
        public string Text;
        public string Standardized;

        public string TranslatedText;

        public TranslationRequest(string text, string[] pre, string[] post, string standardized)
        {
            Text = text;
            PreContext = pre;
            PostContext = post;
            Standardized = standardized;
        }
    }

    internal interface ITranslator
    {
        bool IsUseable();

        /// <summary>
        /// Translates one request synchronously. Returns the translation (also stored in
        /// request.TranslatedText), or null when this translator produced none.
        /// </summary>
        string Translate(TranslationRequest request);
    }
}