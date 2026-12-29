namespace TestFusion.Core.Interfaces;

public interface IDatabaseConnectionCheck {
    Task<bool> CanConnectAsync(CancellationToken cancellationToken = default);
}
