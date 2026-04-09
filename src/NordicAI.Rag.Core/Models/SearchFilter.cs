using JetBrains.Annotations;

namespace NordicAI.Rag.Core.Models;

/// <summary>
/// Filter criteria applied during vector search.
/// </summary>
/// <param name="MustMatch">Metadata key-value pairs that must match exactly.</param>
/// <param name="DocumentIds">If set, restricts results to these document identifiers.</param>
[PublicAPI]
public sealed record SearchFilter(
    IReadOnlyDictionary<string, object>? MustMatch = null,
    IReadOnlyList<string>? DocumentIds = null);
