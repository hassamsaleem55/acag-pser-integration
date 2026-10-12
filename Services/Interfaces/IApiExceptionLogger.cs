namespace ACAG_PSER_Integration.Services.Interfaces;

public interface IApiExceptionLogger
{
    Task LogAsync(Exception exception, string? traceId, string? httpMethod, string? requestPath, string? applicantCnic, CancellationToken cancellationToken = default);
}