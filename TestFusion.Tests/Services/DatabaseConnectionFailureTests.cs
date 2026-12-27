using Npgsql;
using Microsoft.EntityFrameworkCore;
using TestFusion.Services.Services;

namespace TestFusion.Tests.Services;

public class DatabaseConnectionFailureTests {
    [Theory]
    [InlineData("08006", true)]
    [InlineData("28P01", true)]
    [InlineData("3D000", true)]
    [InlineData("53300", true)]
    [InlineData("57P01", true)]
    [InlineData("57P02", true)]
    [InlineData("57P03", true)]
    [InlineData("42P01", false)]
    [InlineData("23505", false)]
    [InlineData("40P01", false)]
    [InlineData("57014", false)]
    public void IsUnavailable_RecognizesConnectionErrorsNotSqlErrors(string sqlState, bool expected) {
        var exception = new PostgresException("Test", "ERROR", "ERROR", sqlState);
        Assert.Equal(expected, DatabaseConnectionFailure.IsUnavailable(exception));
        Assert.Equal(expected, DatabaseConnectionFailure.IsUnavailable(new DbUpdateException("Wrapped", exception)));
    }

    [Fact]
    public void IsUnavailable_RecognizesWrappedTransportError() {
        var exception = new NpgsqlException("Connection refused", new System.Net.Sockets.SocketException());
        Assert.True(DatabaseConnectionFailure.IsUnavailable(new InvalidOperationException("Wrapped", exception)));
        Assert.True(DatabaseConnectionFailure.IsUnavailable(new AggregateException(new InvalidOperationException(), exception)));
    }

    [Fact]
    public void IsUnavailable_DoesNotMisclassifyUnrelatedFailures() {
        Assert.False(DatabaseConnectionFailure.IsUnavailable(new TimeoutException()));
        Assert.False(DatabaseConnectionFailure.IsUnavailable(new OperationCanceledException()));
        Assert.False(DatabaseConnectionFailure.IsUnavailable(new IOException()));
    }
}
