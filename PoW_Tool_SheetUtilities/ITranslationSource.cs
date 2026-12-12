namespace PoW_Tool_SheetUtilities
{
    /// <summary>
    /// The translations AssetVariable needs when it builds sheet cells. Passed in by the handlers so the
    /// request builders do not reach the DeepL/known-translation singletons themselves.
    /// </summary>
    public interface ITranslationSource
    {
        /// <summary>Machine translates text, or returns a known translation of it.</summary>
        string MachineTranslate(string text, string standardizedTerm);

        /// <summary>The translation already recorded for this original text, or null.</summary>
        string GetKnownTranslation(string original);
    }
}
