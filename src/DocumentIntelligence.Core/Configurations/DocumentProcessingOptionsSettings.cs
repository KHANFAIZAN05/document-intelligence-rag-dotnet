namespace DocumentIntelligence.Core.Configurations;

/// <summary>
/// Settings controlling PDF text chunking, semantic retrieval, and question validation.
/// </summary>
public sealed class DocumentProcessingOptionsSettings
{
    public int MaxTokensPerLine { get; set; } = 500;
    public int MaxTokensPerParagraph { get; set; } = 500;
    public int OverlapTokens { get; set; } = 50;
    public int TopKResults { get; set; } = 5;
    public int MaxQuestionLength { get; set; } = 2000;
}

