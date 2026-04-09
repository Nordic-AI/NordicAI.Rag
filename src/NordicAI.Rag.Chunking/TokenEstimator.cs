namespace NordicAI.Rag.Chunking;

/// <summary>
/// Simple whitespace-based token estimator. Approximates token count as word count,
/// which is a reasonable heuristic for English text without depending on a specific tokenizer.
/// </summary>
internal static class TokenEstimator
{
    private static readonly char[] WordSeparators = [' ', '\t', '\n', '\r'];

    /// <summary>
    /// Estimates the number of tokens in the given text.
    /// </summary>
    internal static int EstimateTokenCount(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        return text.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    /// <summary>
    /// Splits text into individual word tokens.
    /// </summary>
    internal static string[] Tokenize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return text.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
    }
}
