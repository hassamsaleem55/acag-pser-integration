using ACAG_PSER_Integration.Models.Configuration;
using ACAG_PSER_Integration.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using System.Data;

namespace ACAG_PSER_Integration.Services;

public sealed class ApiExceptionLogger : IApiExceptionLogger
{
    private readonly string _connectionString;
    private readonly ILogger<ApiExceptionLogger> _logger;

    public ApiExceptionLogger(
        IOptions<PserApiSettings> options,
        ILogger<ApiExceptionLogger> logger)
    {
        _connectionString = options.Value.ConnectionString;
        _logger = logger;
    }

    public async Task LogAsync(
        Exception exception,
        string? traceId,
        string? httpMethod,
        string? requestPath,
        string? applicantCnic,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection =
                new SqlConnection(_connectionString);

            await using var command = new SqlCommand(
                """
                INSERT INTO dbo.ApiExceptionLogs
                (
                    TraceId,
                    HttpMethod,
                    RequestPath,
                    ApplicantCNIC,
                    ExceptionType,
                    ExceptionMessage,
                    StackTrace,
                    InnerException
                )
                VALUES
                (
                    @TraceId,
                    @HttpMethod,
                    @RequestPath,
                    @ApplicantCNIC,
                    @ExceptionType,
                    @ExceptionMessage,
                    @StackTrace,
                    @InnerException
                );
                """,
                connection)
            {
                CommandType = CommandType.Text,
                CommandTimeout = 10
            };

            command.Parameters.Add(
                "@TraceId", SqlDbType.NVarChar, 100).Value =
                (object?)traceId ?? DBNull.Value;

            command.Parameters.Add(
                "@HttpMethod", SqlDbType.NVarChar, 10).Value =
                (object?)httpMethod ?? DBNull.Value;

            command.Parameters.Add(
                "@RequestPath", SqlDbType.NVarChar, 500).Value =
                (object?)requestPath ?? DBNull.Value;

            command.Parameters.Add(
                "@ApplicantCNIC", SqlDbType.VarChar, 13).Value =
                (object?)applicantCnic ?? DBNull.Value;

            command.Parameters.Add(
                "@ExceptionType", SqlDbType.NVarChar, 500).Value =
                exception.GetType().FullName
                ?? exception.GetType().Name;

            command.Parameters.Add(
                "@ExceptionMessage", SqlDbType.NVarChar, -1).Value =
                (object?)exception.Message ?? DBNull.Value;

            command.Parameters.Add(
                "@StackTrace", SqlDbType.NVarChar, -1).Value =
                (object?)exception.StackTrace ?? DBNull.Value;

            command.Parameters.Add(
                "@InnerException", SqlDbType.NVarChar, -1).Value =
                (object?)exception.InnerException?.ToString()
                ?? DBNull.Value;

            await connection.OpenAsync(cancellationToken);

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception loggingException)
        {
            // Do not let a failure in exception logging mask
            // the original application exception.
            _logger.LogError(
                loggingException,
                "Failed to save exception to ApiExceptionLogs. " +
                "Original exception type: {OriginalExceptionType}. " +
                "TraceId: {TraceId}",
                exception.GetType().FullName,
                traceId);
        }
    }
}