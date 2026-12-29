using Npgsql;

namespace TestFusion.Services.Services;

public static class DatabaseConnectionFailure {
    public static bool IsUnavailable(Exception exception) {
        if (exception is PostgresException postgres) {
            return postgres.SqlState.StartsWith("08", StringComparison.Ordinal)
                || postgres.SqlState.StartsWith("28", StringComparison.Ordinal)
                || postgres.SqlState is "3D000" or "53300" or "57P01" or "57P02" or "57P03";
        }
        if (exception is NpgsqlException) { return true; }
        if (exception is AggregateException aggregate) { return aggregate.InnerExceptions.Any(IsUnavailable); }
        return exception.InnerException != null && IsUnavailable(exception.InnerException);
    }
}
