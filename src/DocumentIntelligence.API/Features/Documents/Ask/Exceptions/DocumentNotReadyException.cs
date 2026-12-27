namespace DocumentIntelligence.API.Features.Documents.Ask.Exceptions;

public sealed class DocumentNotReadyException(string message) : Exception(message);

