namespace DocumentIntelligence.API.Features.Documents.Upload.Exceptions;

public sealed class DocumentValidationException(string message) : Exception(message);
