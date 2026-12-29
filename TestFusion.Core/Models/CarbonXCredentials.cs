namespace TestFusion.Core.Models;

public class CarbonXCredentials
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(Password);
}
public sealed class MissingCarbonXCredentialsException(string message = "CarbonX credentials are missing.") : InvalidOperationException(message) { }
